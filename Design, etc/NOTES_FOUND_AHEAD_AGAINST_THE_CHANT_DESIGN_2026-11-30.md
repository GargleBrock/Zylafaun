# Notes found ahead against the known chant: a measurement and a design (2026-11-30)

Counterpoint thread. NOTHING IS BUILT IN THE APP. This document answers the question that stood
with him since 2026-11-29: "shall the design of a plan made ahead from the known chant be drafted
and put to him, with its alternatives and limitations, before anything is built?" He opened the
session with "here, we continue work on the Counterpoint Agent branch" and gave no answer; the
session measured first (his rule) and drafted the design. Whether any of it is built is his.

Occasion: ruling C159 (2026-11-29). Under the writing technique Rhythm figures every written
voice moves whenever the chant moves; the first correction (the chant sounding under Note by
note) writes 1 piece of 32. His question that day: "is it worthwhile looking into creating such
plans?", meaning plans of the voices made ahead against the known cantus firmus.

## 0. In short

- A complete line for ONE voice against the chant as written exists in every one of 213 chants.
- When the voices are fixed one whole voice after another, a later voice has no complete line in
  59% to 74% of the chants, but what is missing is small: 1 to 4 crotchets in a whole piece.
- In the lines that exist, no written voice strikes at 72% of the chant's strikes. So the chant
  as written does allow voices that hold while it moves (what C159 asks for).
- Design proposed: before a voice is written, an exhaustive pass finds every note from which
  the voice can still be completed to the piece's end; the search is offered only such notes,
  and it is told at once where a voice cannot be completed.

## 1. What was measured

Probe `Tests/Zylafaun.Tests/PlanMadeAheadProbe.cs` (PLAN_AHEAD_OUT, _CORPUS, _SETS, _ORDER,
_DUMP). The measurement of 2026-11-29 (`HeldAgainstGivenLineProbe`) counted what ONE held note
is allowed by the given line. It left out each voice's own line and range, the voices against
each other, and parallel fifths, octaves and unisons. This probe counts those.

One voice is the given line: in Palestrina's 499 four-voice movements every voice in turn (1,996
lines); in the program's pieces the cantus firmus (213 chants as written, 171 at twice their
lengths, 19 at four times; the sets of 2026-11-29). The other three voices are found one whole
voice after another. Each voice is found by an EXHAUSTIVE search: every possible line of that
voice is weighed, so where the probe reports that no line exists, none exists under its rules,
however long a search runs.

The rules of the probe (far fewer than the app's):

1p. Note lengths, two kinds. THE MINIM LINES: every note a minim or longer, struck on the bar's
   start for 1 to 4 minims or on the bar's middle for 1 or 2. THE CROTCHET LINES: the lengths
   of the app's second writing technique (on the bar's first crotchet 1, 2, 3, 4, 6 or 8
   crotchets; on its third 1, 2, 3 or 4; on its second and fourth 1, reached by step).
2p. A note's pitch lies in the range that voice has in the piece itself.
3p. A note makes no second, seventh or tritone with any note of the given line or of a voice
   found before it, at its strike and for as long as it sounds, and no fourth with the lowest
   note sounding. One exception: a crotchet of the given line struck off the minim grid, reached
   and left by step as a passing note or a lower neighbour (the chant-passing rule).
4p. Two voices that move at the same moment do not go from a fifth to a fifth, or from an octave
   or unison to an octave or unison.
5p. From its note before, a voice repeats, steps, or leaps a third, a fourth, a fifth, an octave,
   or a minor sixth upward.
6p. Where no note is allowed, the voice is left without a note for that crotchet or minim.

Each voice takes the line with the least time without a note and, among those, the fewest notes
(the longest notes). No suspension and no passing note of a written voice is counted, so the
figures are somewhat below what the app's rules allow. Every line found was checked again by
separate code; none failed (2,399 given lines, both kinds of line, both orders of the voices).

## 2. The figures

Each deviation is the column's figure against Palestrina's, in percent of Palestrina's.

### 2.1 The crotchet lines, voices found in the app's order (top, bottom, inner)

| Figure | Palestrina, each voice in turn | chant as written | deviation | chant at twice its lengths | deviation | chant at four times (19 pieces) | deviation |
|---|---|---|---|---|---|---|---|
| Given lines against which all three voices have a complete line | 89.4% | 26.3% | -71% | 98.2% | +10% | 100.0% | +12% |
| The top voice (found first) has a complete line | 99.9% | 100.0% | 0% | 100.0% | 0% | 100.0% | 0% |
| The bottom voice (found second) has a complete line | 92.8% | 31.5% | -66% | 100.0% | +8% | 100.0% | +8% |
| The inner voice (found third) has a complete line | 96.1% | 82.2% | -14% | 98.2% | +2% | 100.0% | +4% |
| Crotchets without a note in a whole piece, the three voices together (mean) | 0.17 | 4.03 | +2265% | 0.03 | -83% | 0 | -100% |
| Mean length of a note in minims | 3.18 | 2.48 | -22% | 3.27 | +3% | 3.90 | +23% |
| Notes that are crotchets | 0.4% | 10.0% | +2257% | 0.0% | -100% | 0.0% | -100% |
| At a strike of the given line: all three voices strike with it | 26.4% | 17.6% | -33% | 26.0% | -1% | 49.0% | +86% |
| At a strike of the given line: no voice strikes with it | 55.7% | 71.9% | +29% | 57.4% | +3% | 38.6% | -31% |
| Minim-grid places where a complete major or minor triad sounds (lines with the fewest notes) | 59.2% | 65.7% | +11% | 67.6% | +14% | 64.4% | +9% |
| The same, the voice found last chosen for the most triads | 88.9% | 93.3% | +5% | 92.8% | +4% | 89.9% | +1% |

### 2.2 The crotchet lines, the bottom voice found first (bottom, top, inner)

| Figure | Palestrina, each voice in turn | chant as written | deviation | chant at twice its lengths | deviation | chant at four times (19 pieces) | deviation |
|---|---|---|---|---|---|---|---|
| Given lines against which all three voices have a complete line | 89.3% | 40.8% | -54% | 99.4% | +11% | 94.7% | +6% |
| The bottom voice (found first) has a complete line | 99.7% | 100.0% | 0% | 100.0% | 0% | 100.0% | 0% |
| The top voice (found second) has a complete line | 99.2% | 96.2% | -3% | 100.0% | +1% | 100.0% | +1% |
| The inner voice (found third) has a complete line | 90.1% | 42.7% | -53% | 99.4% | +10% | 94.7% | +5% |
| Crotchets without a note in a whole piece, the three voices together (mean) | 0.15 | 1.24 | +717% | 0.01 | -92% | 0.05 | -65% |
| Mean length of a note in minims | 3.27 | 2.55 | -22% | 3.39 | +4% | 3.93 | +20% |
| Notes that are crotchets | 0.3% | 9.6% | +3109% | 0.0% | -100% | 0.0% | -100% |
| At a strike of the given line: all three voices strike with it | 25.8% | 17.4% | -33% | 23.9% | -7% | 48.8% | +89% |
| At a strike of the given line: no voice strikes with it | 57.4% | 72.6% | +27% | 58.1% | +1% | 39.3% | -32% |
| Minim-grid places where a complete major or minor triad sounds (lines with the fewest notes) | 56.4% | 60.6% | +7% | 61.0% | +8% | 54.9% | -3% |
| The same, the voice found last chosen for the most triads | 87.9% | 87.8% | 0% | 91.3% | +4% | 90.5% | +3% |

### 2.3 The minim lines (no crotchet in a written voice)

| Figure | Palestrina, each voice in turn | chant as written | deviation | chant at twice its lengths | deviation | chant at four times (19 pieces) | deviation |
|---|---|---|---|---|---|---|---|
| All three voices have a complete line, order top, bottom, inner | 74.4% | 3.3% | -96% | 98.2% | +32% | 100.0% | +34% |
| Crotchets without a note in a whole piece, that order (mean) | 0.94 | 19.11 | +1931% | 0.06 | -94% | 0 | -100% |
| All three voices have a complete line, order bottom, top, inner | 78.9% | 5.2% | -93% | 99.4% | +26% | 94.7% | +20% |
| Crotchets without a note in a whole piece, that order (mean) | 0.75 | 15.33 | +1940% | 0.02 | -97% | 0.11 | -86% |

A piece's given line is 216 minims long on average as written (432 crotchets; three voices:
1,296 crotchets of voice time), so 4.03 crotchets without a note are 0.3% of the voices' time
and 1.24 are 0.1%.

## 3. What the figures show

1a. A complete line for the voice found first exists against EVERY chant as written (100.0% of
    213, top voice or bottom voice). The app's search, under the C159 experiment, stops in the
    top and bottom voices. So what stops it there is not the chant leaving no line: it is the
    app's further rules, or the way its search goes (one note after another, with a limited
    amount of work). Which of the two is not measured.

2a. Fixing one whole voice before the next is a measured cause of failure. Against the chant as
    written, with the top voice fixed first, the bottom voice has a complete line in only 31.5%
    of the chants; with the bottom voice fixed first, the top voice has one in 96.2%. This holds
    for the first voice as the probe chose it (the fewest notes); the app's first voice is
    chosen differently, so the app's shares will differ.

3a. What a later voice lacks is small: 1.24 crotchets in a whole piece (bottom voice first) to
    4.03 (top voice first), all three voices together. But a search that must give every voice
    a note at every moment cannot finish the piece because of them.

4a. The order matters: bottom, top, inner gives all three voices a complete line in 40.8% of the
    chants as written; the app's order (top, bottom, inner) in 26.3%.

5a. The chant as written allows holding. In the lines found, no written voice strikes at 71.9%
    of the chant's strikes, and all three strike with it at 17.6%. (Under Rhythm figures the
    written voices strike with the chant at 99.9% of its crotchets.) Crotchets are needed for
    10% of the notes; without any crotchet in the written voices only 3.3% of the chants can be
    completed.

6a. Complete triads are within reach: 60.6% to 65.7% of the minim-grid places with the lines of
    the fewest notes, 87.8% to 93.3% when the voice found last is chosen for triads (Palestrina's
    own music has complete triads 50.4% of the time).

7a. The chant at twice its lengths behaves as one of Palestrina's own voices does, or better
    (98.2% and 99.4% of the chants completed, against 89.4% for his voices). This agrees with
    the measurement of 2026-11-29.

8a. Even against Palestrina's own voices the probe's rules complete all three voices in 89%
    of the lines, not 100%: his music uses the suspension and the dissonant passing note, which
    the probe does not count.

## 4. The design

### 4.1 What is found ahead: three forms

The chant is known whole before any voice is written. Three forms of what could be worked out
from it ahead of the writing:

1b. **A sonority for each stretch of the chant.** A list of stretches (start, end), each with the
    pitch classes that can be held through it. The search prices or withholds notes outside it.
    - For: small; every voice's line stays free; it is the form named to him on 2026-11-29.
    - Against: it holds no voice. It cannot tell whether the voices can be connected from one
      stretch to the next without parallels, within their ranges, by allowed moves. Findings 2a
      and 3a above are exactly failures of connection, so this form would not have seen them.

2b. **A complete line for each voice, fixed ahead.** The lines the probe found, written into the
    piece as they are, the search adding nothing or only ornaments.
    - For: it exists for nearly all the time (99.7% to 99.9%).
    - Against: such a line obeys only the probe's few rules, holds no dissonance at all, and its
      note lengths are the longest possible, not Palestrina's. The fitted values of the second
      writing technique (ruling C154: 354 of 440 measured values within a tenth of his) would
      no longer decide the notes.

3b. **A table of the notes from which the voice can be completed** (recommended). For one voice,
    against the chant and the voices already written: for every place of the piece and every
    pitch of the voice's range, whether a voice whose note of that pitch ends at that place can
    still be continued to the piece's end under the table's rules. It is found by one exhaustive
    pass from the piece's end back to its start, in a few thousandths of a second.
    - For: the search keeps choosing every note itself, by its own rules, prices and draws at
      Palestrina's rates; the table only removes the notes that lead to a place where no note is
      allowed. It also tells, BEFORE the voice is begun, whether the voice can be completed at
      all, and if not, at which places.
    - Against: the table's rules are fewer than the app's, so a note the table calls
      completable can still lead to a dead end under the app's other rules. And it is made
      voice by voice: it does not choose an earlier voice so that the later ones fit (see 4.3).

### 4.2 How the search uses the table (stage one)

Under Note by note, when a voice (or the pair of inner voices) is about to be written:

1s. The table is made for that voice against everything that sounds and stands: the chant where
   it sounds (the C159 experiment), the voices already written, and the voice's own fixed tones
   (the tones a cadence plan or a point of imitation has pinned). The pinned tones are in the
   pass: at their places only the pinned pitch is allowed.
2s. In `JointVoiceSearchEngine.EnumerateNotes`, each candidate (a length and a pitch) is looked
   up by the place where it ends. Where at least one candidate is completable, the candidates
   that are not are withheld (the form of ruling C134: withholding, not a price). Where none is
   completable, nothing is withheld.
3s. The table is made again whenever what it was made against changes: a voice written again
   after a seed increment (ruling C151). For the two inner voices, which are written together,
   each one's table is made against the chant and the outer voices only.

### 4.3 Where the table says a voice cannot be completed

At such a place (1 to 4 crotchets a piece by the probe) the alternatives, each a musical
decision of his:

1c. **The earlier voice is written again from before that place** (recommended first). The table
    names the place before a single note of the new voice is written; the earlier voice keeps
    its music before that place and is written again from there with the seed incremented,
    as ruling C151 already does for a phrase where the search laboured.
2c. **The voice rests there.** A rest of a crotchet or a minim inside a phrase. Palestrina's
    rests begin on the bar's start 98.2% of the time; how often he rests for so short a time
    inside a phrase is not measured here, and would be measured before this is chosen.
3c. **The search is left to its dissonance licences there** (the passing note, the suspension),
    which the table does not count. Nothing is done; the voice is simply not withheld anything
    at that place. This is what stage one does by itself (4.2 item 2s).
4c. **The two outer voices are found together.** A table over pairs of notes (top and bottom at
    once), so that neither is fixed without the other. It answers finding 2a directly. It costs
    about a second of computing for a piece and is a larger build; a later stage.

### 4.4 The order of the voices

The probe completes more chants with the bottom voice first (40.8% against 26.3%). The app
writes top, bottom, inner (rulings C9 and C10-12: the top voice written whole keeps its contour;
ruling C154 carried that order into Note by note). Changing
the order under Note by note with the chant sounding is a separate decision of his; stage one
does not change it. It can be measured in the app once stage one exists.

### 4.5 Stages, each gated on a measurement and his word

| Stage | What | Gate (all eight modes, ruling C152) |
|---|---|---|
| 1 | The table (4.1 form 3b) and its use (4.2), on a style switch, off as shipped | With the switch off, every piece of both techniques identical to before. With it on: pieces written with the chant sounding (today 1 of 32), and with the melody unheard (today 233 of 240) |
| 2 | Where a voice cannot be completed: the alternative he chooses of 4.3 | Pieces written; Palestrina's measured values (the 55 of C152) not worse |
| 3 | The table's rules brought nearer the app's: the written voice's passing crotchet, the suspension | Fewer dead ends after the table than in stage 1 |
| 4 | The lengths drawn at Palestrina's rates AMONG the lines that can be completed (the pass can count them), in place of today's draw note by note | His note lengths by place in the bar, within a tenth |
| 5 | The two outer voices found together (4.3 alternative 4c); a triad aim in the table | Pieces written; complete triads against his 50.4% |

### 4.6 Where the code would go

- New: `Services/Generators/Counterpoint/JointVoiceSearch/CompletableNoteTable.cs`. A class with
  no window: it takes the voices that stand (lists of start, length, pitch), the voice's range,
  the mode's pitches, the note lengths by place in the bar, the pinned tones; it returns, for a
  place and a pitch, whether the voice can be completed from there, and the list of places where
  it cannot.
- Changed: `JointVoiceSearchEngine` (`EnumerateNotes`, and where a voice's writing begins);
  `MultiVoiceComposer` (passes the sounding chant and the written voices);
  `StyleProfiles.cs` (the switch, Texture profile, after "Chant sounds under note by note");
  `Help/Content/style-library-values.md`; tests; the Style Library's count of values (727 to 728).
- A NAME is needed, and "plan" is taken: in this program a plan is the piece's plan (its
  sections, cadences and points of imitation), the cadence plan, the imitation plan. By his rule
  (one term, one meaning) the new thing takes another name. Proposed: "completable notes"
  (the table: `CompletableNoteTable`; the style value: "Only completable notes offered under
  note by note"). His to rule.

## 5. Simplifications of Palestrina's practice the design embeds (his to decide before a build)

1e. The voices are still written one after another (stages 1 to 4). Palestrina's voices are
    conceived together. The table makes each voice's writing surer; it does not make the
    earlier voice give way to the later one. Stage 5 is the first step toward that.
2e. The table counts only consonant notes for the written voice (no suspension, no passing note
    of its own) until stage 3. Where only a dissonance could continue a line, the table calls
    the line not completable; there the search is withheld nothing.
3e. The chant keeps its rhythm as written (ruling C12, fifth amendment). The measurement shows
    this is possible, at the price of crotchets in the written voices (10% of the notes found).
    The question of 2026-11-29 (new note lengths for a sounding chant) stays open beside it.
4e. The table knows nothing of what makes a line good: its shape, its peak, the imitation of a
    subject beyond the pinned tones. Those stay with the search's prices.
5e. Under the C159 experiment the cadences and points of imitation are planned as for a melody
    that is not heard. The table takes their pinned tones as fixed; where a pinned tone cannot
    be reached, the table reports it, but which gives way (the tone or the voice) is today's
    rule (the plan's tone is given up).

## 6. LIMITATIONS

1f. Nothing here is heard. The probe's lines are not pieces; nobody has listened to one.
2f. The probe's rules are far fewer than the app's. "A complete line exists" means under those
    rules; under the app's rules fewer exist. How many is unknowable until stage one is built
    and measured.
3f. The 213 chants are those of the pieces the first technique finished on 2026-11-29 (213 of
    240); the 27 it did not finish are not among them. The chants are as the first technique
    reads them (repeated notes not joined); the second technique joins repeated notes, which
    makes longer notes and should be somewhat easier.
4f. The ranges are those the written voices had in the finished pieces, not the ranges the app
    draws before writing.
5f. The probe's first voice is the one with the fewest notes. Finding 2a (the order) is measured
    for that choice only.
6f. The set at four times the chant's lengths holds 19 pieces.
7f. Stage one changes no piece while its switch is off; this must be shown by composing the same
    seeds before and after (it is the gate). With the switch on, every piece written under it
    changes.
8f. Whether stage one makes the C159 experiment usable is not known. If the app's other rules
    are what stops the top and bottom voices (finding 1a), the table will show it: the search
    will still stop, at places the table called completable, and those places can then be read.
9f. The sets live in the scratchpad of session fa498ea4 and the probe's full reports in that of
    session 3c57f5e9; both folders can be cleared by the machine. The sets can be composed again
    with `SilentFrameProbe` (settings in `CHANT_AT_TWICE_ITS_LENGTHS_MEASUREMENT_2026-11-29.md`).

## 7. Questions for him (one at a time)

1g. Shall stage one be built as an experiment on its own switch, off as shipped, and measured?
    (Before a voice is written, a table of the notes from which that voice can be completed to
    the piece's end; the search offered only such notes.) *Recommended: yes.*
2g. Where a voice cannot be completed (4.3): the earlier voice written again from before that
    place, a rest, or the voice left to its dissonance licences?
3g. The name (4.6): "completable notes", or his own word.
4g. The order of the voices under Note by note with the chant sounding (4.4), after stage one
    is measured.

Still open from before, unchanged: new note lengths for a sounding chant; keep or remove the
C159 experiment and the hold experiment; the first technique in free-fabric mode; the misread
beat under C58; the chant at twice its lengths as a style value.

## 8. Later the same morning: his reply (ruling C160) and two more measurements

Told that stage one "does not make an earlier voice give way to a later one", his words: "A good
soprano line is paramount, and I don't necessarily mean the soprano voice. I mean the line heard
as the top line, voice crossings included. That suggests we may need some flexibility in terms
of modifying voices already built, and since this is modal, the shape of the bass line is less
important than it is in tonal music. That suggests that we should try begining with the two
outer voices found together. Thoughts?" The principle is ruling C160. The two suggestions were
measured before anything was proposed to be built.

### 8.1 The order of writing alone, in the app's present search

The search has test switches for the order (`SILENT_FRAME_PHASES`). The C159 experiment on (the
chant sounding under Note by note), 4 seeds in each of the eight modes, 60 seconds a piece,
today's build and today's melody store. Palestrina's figure does not exist for these rows: they
count pieces the search finished.

| Order of writing | Pieces written, of 32 |
|---|---|
| The top voice whole, the bottom voice whole, the inner voice (the app's order) | 1 |
| The two outer voices together, then the inner voice | 1 |
| The top voice whole, then the other voices together | 1 |
| Every voice together | 2 |

The second row equals the first in every count (the kinds of dead end, the voice where the
search stopped: the top voice 16 times, the bottom voice 14). The app's order already ends, when
one voice after another fails, in attempts that write the outer pair together (the rebuild of
ruling C9-31), so the two rows may be the same attempts; that reading is not verified. What is
measured: in the present search the order of writing changes nothing.

### 8.2 The two outer voices found together by exhaustive search

`PlanMadeAheadProbe` with `PLAN_AHEAD_PAIR=on`: every PAIR of lines of the top and bottom voices
is weighed against the given line (the state is what each of the two voices sounds and for how
much longer; the rules are those of section 1, the two voices judged against each other as
against the given line), then the inner voice is found against the three. The pair found is
never worse than the same two voices found one after another (checked for every given line: 0
cases); every result passed the separate check of the rules.

| How the voices are found (the crotchet lines) | Palestrina, each voice in turn | chant as written | deviation | chant at twice its lengths | deviation |
|---|---|---|---|---|---|
| Top, bottom, inner, one after another: all three have a complete line | 89.4% | 26.3% | -71% | 98.2% | +10% |
| Bottom, top, inner, one after another: all three have a complete line | 89.3% | 40.8% | -54% | 99.4% | +11% |
| THE TWO OUTER VOICES TOGETHER, then the inner: all three have a complete line | 94.7% | 65.7% | -31% | 99.4% | +5% |
| The same: the top voice has a complete line | 99.9% | 100.0% | 0% | 100.0% | 0% |
| The same: the bottom voice has a complete line | 99.7% | 100.0% | 0% | 100.0% | 0% |
| The same: the inner voice has a complete line | 94.8% | 65.7% | -31% | 99.4% | +5% |
| The same: crotchets without a note in a whole piece (mean) | 0.08 | 0.55 | +612% | 0.01 | -92% |
| The same: at a strike of the given line, no voice strikes with it | 54.9% | 69.2% | +26% | 54.7% | 0% |
| The same: at a strike of the given line, all three voices strike with it | 17.6% | 11.2% | -36% | 16.9% | -4% |

The pass over pairs took 2 to 3 seconds of one processor for a piece in the probe (its code is
not tuned for speed).

### 8.3 What the two measurements show

1h. His suggestion is supported: found together, the two outer voices have complete lines
    against every one of the 213 chants as written, and the share of chants with all three
    voices complete rises from 26.3% (the app's order) to 65.7%.
2h. It must be done by an exhaustive pass over pairs. Writing the outer pair together in the
    present search (one note after another) finishes no more pieces than today.
3h. The inner voice is then the voice that cannot be completed: in 34.3% of the chants, by
    0.55 crotchets in a whole piece. This is where a voice already found must give way. By his
    order of 2026-11-05 the bass gives way first.
4h. Nothing here judges the line heard as the top line where voices cross (C160). The pass
    over pairs treats the top VOICE. The August measurement (`TOP_LINE_TENURE_PLAN.md`) is the
    material for that; it is unbuilt.

### 8.4 The design changed accordingly (proposed; nothing built)

Stage one of section 4.5 becomes the table over PAIRS of notes of the two outer voices:

- Before the outer voices are written, one exhaustive pass finds, for every crotchet of the
  piece and every state of the pair (what each of the two voices sounds, and for how much
  longer), whether BOTH voices can be completed from there.
- The search writes the two outer voices together (the order its test switch 1 already has)
  and is offered only notes that leave the pair completable.
- Which pair is good is still decided by the search's own prices. To make the top line
  paramount (C160), the prices of the top voice (its design of contour and extrema, C94) count
  before the bottom voice's; the bottom voice takes what lets the top voice have its line.
- The inner voice is then written with its own table (section 4.1 form 3b). Where it cannot be
  completed, the table names the place before the voice is begun, and the pair is found again
  from before that place with the bottom voice changed first (his order of 2026-11-05), then
  the top voice.

Its simplifications, added to section 5: the inner voice is still found after the outer pair,
not with it; the top line is judged as the top voice's line until the heard top line is built.
Its limitations, added to section 6: the pass over pairs costs seconds for a piece; the probe's
pair takes the fewest notes, so nothing is known yet of how good a top line the app's prices
find among the completable pairs; all of 2f and 8f applies.

The question now put in place of 1g: shall this be built as an experiment on its own switch,
off as shipped, and measured (the two outer voices found together by a table over pairs of
notes, the search offered only notes that leave both voices completable)?

## 9. Built on its switch and measured (2026-11-30, afternoon; ruling C160 first amendment)

His answer: "yes, build it on its own switch and measure".

### 9.1 What was built

- **The switch:** style value "Outer voices found together under note by note"
  (`TextureProfile/OuterVoicesFoundTogetherUnderNoteByNote`, the last row of the Texture profile,
  off as shipped; 728 values; help entry in `Help/Content/style-library-values.md`). It acts
  under the writing technique Note by note, with the chant sounding or not.
- **The table:** `Services/Generators/Counterpoint/JointVoiceSearch/CompletableNoteTable.cs`. For
  one voice or for two voices written together, one exhaustive pass from the piece's end to its
  start finds, for every crotchet and every state of the voices (what each sounds, and for how
  many more crotchets), the FEWEST crotchets that must be left without a note from there on
  (0 = the voices can be completed). Its rules are those of section 1. It is asked only about
  what follows a note; the note itself is judged by the search alone.
- **The search** (`JointVoiceSearchEngine`): with the request's `OuterVoicesFoundTogether`, the two
  outer voices are written together from the first attempt, the upper voice choosing first
  where both are due (`PickVoice`); a table is made when a phase of one or two voices begins
  (`PrepareCompletableTable`: the outer pair, then the inner voice against them); where a note
  is chosen, the candidates that leave more crotchets without a note than the best candidate
  are withheld (`WithholdNotCompletable`). The Inspector log names the bars where a voice cannot
  be completed.
- **For measuring only:** counts written to the run's totals; the test switches
  `SILENT_FRAME_TABLE_NOTES_ONLY=on` and `SILENT_FRAME_CHANT_UNDER_HOLD=free` (9.4).
- **Where the build differs from 8.4 as proposed:** the top voice comes first only in the order
  of choosing (its prices are not weighted above the bottom voice's); where the inner voice
  cannot be completed nothing is done yet beyond the Inspector's line; the table counts
  crotchets where it was proposed as yes or no.
- **What the table does not cover:** a bar a voice does not write note by note (a rest, an
  entry of a point of imitation, a cadence, a phrase's closing bar). With the plans on that is
  half of the voices' time (49%).

### 9.2 With the switch off nothing changes

The same 240 seeds a technique, composed by this morning's committed code (exported and built
apart, `obj\head-src-1130`) and by today's build with every switch off.

| Technique | Pieces written by both | Identical | Different |
|---|---|---|---|
| Rhythm figures | 226 | 226 | 0 |
| Note by note | 233 | 232 | 1 |

The one piece that differs (Hypodorian, seed 6) was composed four more times, twice by each
build: all four are identical to this morning's. The same build had written it both ways, as
three pieces did on 2026-11-29 (not traced; the time limit under load). Yesterday's sets could
not serve as the baseline: the full merge of 2026-11-29 afternoon brought a change to the chant
generator into this tree, so more than half of the commissioned chants are other chants today.

### 9.3 With the switch on

32 pieces a trial (4 seeds in each of the eight modes), 60 seconds a piece. Palestrina's figure
does not exist for these rows: they count pieces the search finished.

| Trial, the chant sounding (ruling C159's switch on) | Pieces written, of 32 |
|---|---|
| As it stood (the switch off) | 1 |
| The switch on | 0 |
| No cadences or imitation planned, the switch off | 2 |
| No cadences or imitation planned, the switch on | 0 |

With the melody not heard (the technique as it ships), 240 pieces: the switch off 233 (235 by
this morning's code), the switch on 235. Whether the 55 measured values of ruling C152 are
kept with the switch on was not measured.

**So the table does not yet make the chant-sounding experiment write pieces.**

### 9.4 What the table shows about the search (the chant sounding, the switch on, plans on)

| Count over the 32 pieces | |
|---|---|
| Tables made (one each time the voices are begun again) | 553 |
| Tables in which the voices can be completed | 422 (76%) |
| Time to make a table | 0.2 to 0.5 seconds |
| Decisions put to the table | 362,271 |
| Decisions at which it withheld notes | 223,744 (62%) |
| Places where the search found NO note, and the table allows a note there | 165,742 |
| Places where the search found no note, and the table allows none either | 11,478 |

1i. At 94% of the places where the search finds no note, a consonant note exists from which the
    voices could be completed. The search's dead ends are not places where the chant leaves no
    note; its own further rules refuse the notes there. (Finding 1a asked which of the two.)
2i. The rule that refuses them is, most often by far, the pair rule (the dissonance grammar
    between two voices). Its own account of the refusals, for the notes the table allows, all of
    them consonant with the chant at that moment:
    - "suspension resolved by leap, not down by step": 256,395
    - "dissonance left by leap, no device licenses that exit": 270,063
    - "suspension resolution delayed (dissonance still held)": 74,396
    - "dissonance left by repetition": 38,623; "upper neighbour": 42,192
    So the pair rule reads the voice's NOTE BEFORE as a dissonance against the chant that must
    now be resolved, and refuses every note that is not that resolution.
3i. How it comes to read it so, in the code (`PairContext`): for the vertical that stood before,
    it takes the chant's note before its present note. When the chant has moved several times
    under a written voice's held note, that is the chant's LAST note under the hold, not the
    note that sounded when the held note was struck.
4i. TWO TESTS BY SWITCHING OFF, AND NEITHER RAISED THE COUNT, so no single cause is pinned:
    - the written voices kept to the table's own consonant notes
      (`SILENT_FRAME_TABLE_NOTES_ONLY=on`): 1 of 32 with no plans, 2 of 32 with plans;
    - the pair rule made to read the chant's note at the held note's own strike
      (`SILENT_FRAME_CHANT_UNDER_HOLD=free`): 0 of 32 with and without the table. The refusals
      "against the chant that strikes at the same moment" fell (the charge "suspension
      resolved by leap up" from 125,782 to 42,552) and refusals "against the chant that holds"
      rose in their place ("dissonance left by leap down" from 35,676 to 138,850).
5i. What stands: the search's rules for leaving a dissonance were made for voices that move
    with the given line (Rhythm figures) or for a melody that is not heard. Against a chant
    that moves under a held note they ask resolutions of the held voice in several forms. That
    is a matter of the rules themselves (what a held note owes when the chant moves under it),
    to be settled with him; a table of notes cannot cure it.

### 9.5 Limitations

1j. Nothing was heard. No listening pieces were made: with the chant sounding none is written.
2j. The counts of 2i are counts of refused notes at dead places, not causes; 4i shows that
    removing one of them moves the refusals elsewhere.
3j. With the melody not heard the switch changes every piece (the outer voices are written
    together, the upper first); only the count of pieces written was measured.
4j. The table costs 0.2 to 0.5 seconds each time the voices are begun again, several times a
    piece.
5j. The baseline folder `obj\head-src-1130` (this morning's code, built) is kept for the next
    session; it is not in git.

### 9.6 The next step proposed

To settle, with him, what a written voice's held note owes when the chant moves under it,
case by case from Palestrina's own practice (each of his voices in turn taken as the given
line: how a voice leaves a note that another voice has moved under), and then to write the
pair rule's reading of the note before accordingly, under the C159 experiment's switch.

## 10. What a held note owes when the chant moves under it (2026-11-30, evening; ruling C162)

Put to him: when the chant moves under a written voice's held note, (1) where the chant's note
under it is a passing note or a lower neighbour on a weak crotchet, the held voice owes nothing
and afterwards goes wherever its own line allows; (2) where the chant strikes a dissonance
under it on the bar's start or middle, the held note is a suspension and the held voice must
step down next. His answer: "yes, that's the rule I want".

### 10.1 Palestrina's practice (probe `HeldNoteLeftProbe`)

His 499 four-voice movements; 163,557 held notes of a minim or longer, each taken with each
other voice that strikes at least one note while it sounds. A bar is a semibreve.

| What the other voice strikes under the held note | Share of the held notes | The held voice then steps down | steps up | rests | repeats | moves by a third or more |
|---|---|---|---|---|---|---|
| A dissonance on the bar's start | 10.2% | 99.0% | 0.1% | 0.1% | 0.5% | 0.2% |
| A dissonance on the bar's middle | 2.1% | 48.6% | 22.6% | 10.2% | 6.9% | 11.7% |
| Another dissonance, no passing note or lower neighbour | 0.6% | 36.1% | 20.7% | 12.0% | 6.8% | 24.3% |
| Only passing notes and lower neighbours | 20.7% | 30.1% | 16.7% | 14.9% | 12.9% | 25.2% |
| No dissonance | 66.4% | 39.4% | 17.0% | 18.3% | 8.2% | 17.1% |

After a dissonance on the bar's start the held note sounds on a minim or less in 99.6% of the
cases. So part (1) of the rule is his practice, part (2) is his practice on the bar's start, and
on the bar's middle it is not: there his held voice steps down no oftener than half the time.

### 10.2 What was built (under C159's switch, no new switch)

1k. Part (1): in `PairContext`, where the vertical before would be the held note against the
    chant's last note under it and that note is a licensed passing note or lower neighbour, no
    vertical before is read, so the held voice is asked for no resolution.
2k. Part (2) on the bar's start stands as the program had it. On the bar's middle nothing was
    changed (the held note is still refused there); the figure above was put to him.
3k. Found by the same counts and corrected: a voice's first note after a rest was judged against
    its last note before the rest and the chant's note just before the entry; no vertical
    before is read across a voice's rest where the chant sounds (ruling C26).
4k. The chant-passing rule is applied to a note a tie carries into the next bars
    (`GivenStrikeUnlicensedUnderATie`), where it had been applied inside the note's own bar only.

### 10.3 Measured (the chant sounding; 32 pieces a trial; the merged code of that afternoon)

| Trial | Pieces written, of 32 |
|---|---|
| Before the change | 2 |
| With 1k | 3 |
| With 1k to 4k | 3 |
| With 1k to 4k and the switch of section 9 | 1 to 2 |
| With 1k to 4k, no cadences or imitation planned | 2 |
| With 1k to 4k, the chant at twice its lengths, 120 seconds a piece | 7 (4 with the switch of section 9) |

Palestrina's figure does not exist for these rows. The places where the search finds no note
though the table allows one fell from about 166,000 a run to about 110,000 (with no plans from
102,000 to 68,000), and the refusal that led before 3k ("suspension resolved by leap, not down
by step", 154,000) is gone. THE COUNT OF PIECES HAS NOT RISEN.

What the counts name next, not acted on: a tone that a cadence or imitation plan fixes, struck
dissonant against the chant's held note (97,072; those plans are made as for a melody that is
not heard); and the written voices' own passing notes whose onward step does not fit. With the
voices kept to the table's consonant notes and no plans it is still 2 of 32, so more remains
than these two.

With every switch off the pieces are those of the code before the change: Note by note 232 of
232 identical, Rhythm figures 216 of 216.

### 10.4 Limitations

1m. Nothing heard. The experiment still writes few pieces.
2m. Each count names a refused note at a place where no note was found. Removing the leading
    one has, three times now, brought another to the top; how many remain cannot be said.
3m. The chant generator changed at the afternoon's merge, so these counts are of other chants
    than those of sections 2 to 9.

### 10.5 The bar's middle, split (2026-11-30, later evening)

Put to him: where the chant strikes a dissonance under a held note on the bar's middle, (a) the
held note stays refused, (b) it is a suspension that must step down, (c) it is allowed and its
voice is free. He asked which brings the program closer to Palestrina. `HeldNoteLeftProbe` now
splits the row "A dissonance on the bar's middle" (3,486 held notes) by the moving voice's first
dissonant note there.

| The moving voice's dissonant note on the bar's middle | Share | The held voice then steps down |
|---|---|---|
| A minim passing note | 28.9% | 48.2% |
| A minim neighbour | 21.3% | 47.4% |
| Shorter than a minim, passing downward | 33.0% | 56.7% |
| Longer than a minim, reached and left by step | 11.0% | 24.7% |
| Shorter than a minim, passing upward | 0.2% | (6 notes) |
| Shorter than a minim, a neighbour | 0.1% | (5 notes) |
| Longer than a minim, reached or left otherwise | 2.9% | 66.7% |
| A minim or shorter, reached or left by leap, or after a rest | 2.5% | 44.3% |

The held note ends while the dissonant note still sounds (the shape of a suspension) in 12.4%
of the cases, and even then steps down only 50.3%. So on the bar's middle the dissonance is the
moving voice's own figure, and the held voice owes nothing; after no dissonance it steps down
39.4%.

| Option | The program | Palestrina | Deviation |
|---|---|---|---|
| (a) Refused | 0% of held notes | 2.1% | -100% |
| (b) Must step down | 100% step down | 48.6% | +106% |
| (c) Free | as its line allows | 48.6% | not measured (too few pieces written) |

Answer given: (c), limited to the chant's notes reached and left by step (passing or neighbour
minims, a downward passing crotchet, a longer note), which covers 94% of his cases; the chant's
leaps and upward crotchets there stay refused. The engine's test switches
`ProbeChantPassingMinimAllowed` and `ProbeChantPassingMiddleCrotchetAllowed` (2026-11-15) already
allow two of these figures.

### 10.6 Built and measured (ruling C162 first amendment)

His order: "yes, build it on the switch and measure". Built under C159's switch (no new switch):
`JointVoiceSearchEngine.MiddleStepFigure`, read by `ChantStrikeUnlicensed` and
`GivenStrikeLicensedAsPassing`. Test switch SILENT_FRAME_CHANT_MIDDLE=refused restores the
refusal. (A first run of the "before" trials was void: the switch was set only on the test
program's own path, so every set had the amendment on. The switch is now set once for a run.)

With every switch off nothing changes: the evening's sets came out again, Note by note 232 of 232
identical, Rhythm figures 217 of 217.

The chant sounding, one build, before against after:

| Trial | Before | After |
|---|---|---|
| The chant's lengths, 96 pieces, 60 s each | 3 written | 2 written |
| The same, no cadences or imitation planned | 6 | 7 |
| The chant at twice its lengths, 32 pieces, 120 s each | 8 | 6 |
| Dead ends naming the refused chant note as a leading refusal, chant's lengths | 83 of 93 | 78 of 94 |
| The same, at twice its lengths | 5 of 24 | 1 of 26 |

Palestrina's figure does not exist for these rows. THE COUNT OF PIECES HAS NOT RISEN; the
differences are within the run-to-run variation at the time limit.

What the rule still refuses at the chant's own lengths (SILENT_FRAME_CHANT_REFUSALS_OUT, 96
pieces, 55.2 million refusals counted over the search, so weighted by the search's effort, not by
places in the music): a crotchet on a weak crotchet left by leap 12.1%, an upper neighbour
crotchet there 8.7%, reached by leap 8.2%, a minim struck on a weak crotchet passing downward
8.2%, a crotchet there after a rest or a repeated note 6.4%; then minims on weak crotchets
(neighbours, leaps) and crotchets on the bar's middle reached or left by leap. In Palestrina all
of these are in the row "another dissonance, no passing note or lower neighbour", 0.6% of held
notes (section 10.1): his moving voices seldom strike them under a held note. At twice the
chant's lengths these refusals almost vanish from the dead ends, and the pair rule, the mode's
bans and the rule on leaving a struck dissonance lead.

### 10.7 Which of Palestrina's movements have a given line (2026-11-30, later evening)

His question: "how many of our Palestrina corpus use Cantus Firmus, and is that what you're
basing it off of? Is that where your weights or preferences come from? You are talking about
writing with a given line here, yes, no?"

The figures of sections 10.1 and 10.5 are from ALL his 499 four-voice movements: any voice
moving under any other voice's held note, both written freely. They are not from a given line.
The style's weights are fitted to all his movements of each mode (rulings C142, C152); nothing
in the fitting picks out a given line.

`CantusFirmusVoiceProbe` (CF_VOICE_OUT / CF_VOICE_CORPUS) reads from the notes alone which
movements have a voice in long notes, as a cantus firmus moves (the voice with the largest share
of notes a semibreve or longer; the other voices' median share is 29.8%):

| That voice's notes a semibreve or longer | All movements | Four-voice movements | Masses |
|---|---|---|---|
| 95% or more | 80 of 1,319 | 22 of 499 | 21 of 102 |
| 90% or more | 89 of 1,319 | 25 of 499 | 22 of 102 |
| 80% or more | 107 of 1,319 | 27 of 499 | 28 of 102 |

Of the 25 four-voice movements at 90%, two are chordal passages (the other voices also mostly
long: Missa Brevis, Benedictus_11_b; Missa Spem in alium, Sanctus_55_c), so about 23 have a
given line. They are mostly short sections (Benedictus, parts of the Sanctus, Kyrie, Credo,
Gloria) of Ecce sacerdos magnus (6), Ave Maria (1596), Veni creator Spiritus, L'homme armé
(1570), Ut re mi fa sol la, Ad coenam Agni, In festis Apostolorum (II), In majoribus duplicibus
(2 each) and others. In 88 of the 89 movements the long-note voice has NO note shorter than a
minim. The chant sounding under Note by note moves 74.0% in crotchets (measured 2026-11-29, `HeldAgainstGivenLineProbe`). So in his
writing with a given line, the given line is the slow voice and the others move against it;
in ours the chant moves under the written voices' held notes, the reverse. His ruling of
2026-08-03 (C17) already put it: roughly seven of his 103 masses are cantus-firmus masses
proper, and the style's rule that followed keeps the sounding chant as an option with no
expectation that it succeeds at four voices or more.

## 11. The sounding chant in long notes, as Palestrina's given lines move: measured (2026-12-01)

The question of section 10.7 stood unanswered: when the chant sounds, (a) it keeps its own
rhythm and its rules come from Palestrina's free voices, as now, or (b) it sounds in long notes
as his given lines do and its rules come from his cantus-firmus movements. Measured before it
is put again. Nothing the app does was changed; no ruling.

HISTORY THAT BEARS ON IT. Until 2026-11-13 every chant that sounded was read in equal
semibreves (ruling C12). He asked of a 169-bar piece "why was it commissioned in whole notes?"
and ruled the whole-note rule gone entirely (C12 fifth amendment). Reading (b) as measured here
is not that rule: every note is made four times as long, so the chant keeps its own rhythm,
slowed (its ordinary crotchet a semibreve, its minim a breve).

### 11.1 Palestrina's given lines themselves (`CantusFirmusVoiceProbe`, new sections)

A given line: the voice with 90% or more of its notes a semibreve or longer, where the other
voices' median share is under 60% (this leaves out the chordal passages). 23 four-voice
movements; 80 of any number of voices.

| Note length of the given line | Four-voice movements (23) | Any number of voices (80) |
|---|---|---|
| Shorter than a minim | 0.0% | 0.1% |
| A minim or dotted minim | 1.0% | 0.9% |
| A semibreve | 30.0% | 33.6% |
| A dotted semibreve | 2.2% | 3.3% |
| A breve | 50.6% | 41.9% |
| Between a breve and a long | 5.2% | 8.7% |
| A long or more | 11.0% | 11.6% |

From one note to the next (four-voice): by step 58.1%, the same note again 18.0%, by a third
11.4%, after a rest 7.8%, by a fourth or fifth 4.7%. The given line is silent for 25.5% of the
movement on average.

The voices written against a given line, beside the voices of his four-voice movements with no
given line: crotchets 27.7% against 20.7% (+34.0%), minims 43.0% against 48.6% (-11.4%),
semibreves or longer 27.2% against 29.2% (-6.6%), shorter than a crotchet 2.0% against 1.6%
(+25.5%).

### 11.2 What a held note owes when HIS GIVEN LINE moves under it

`HeldNoteLeftProbe` with HELD_LEFT_MOVER=given-line (only the movements with a given line, the
given line the moving voice; HELD_LEFT_VOICES=any for any number of voices).

| Held notes under which the moving voice strikes | Any voice moving, all 499 four-voice movements (section 10.1) | His given line moving, 23 four-voice movements | His given line moving, 80 movements |
|---|---|---|---|
| Held notes read | 163,557 | 445 | 1,598 |
| A dissonance on the bar's start | 10.2% | 29.4% | 21.4% |
| A dissonance on the bar's middle | 2.1% | 0.2% (1 note) | 0.2% (3 notes) |
| Another dissonance, no passing note or lower neighbour | 0.6% | 0.0% | 0.0% |
| Only passing notes and lower neighbours | 20.7% | 0.0% | 0.0% |
| No dissonance | 66.4% | 70.3% | 78.4% |
| After a dissonance on the bar's start the held voice steps down | 99.0% | 100.0% (131 of 131) | 98.0% (of 342) |

So against his given line there is ONE figure: the given line strikes a dissonance on the
bar's start under a held note, and the held voice steps down (the suspension), nearly three
times as often as among his free voices. Rulings C162 item (1) and C162's first amendment (the
chant's passing notes on weak crotchets, its step figures on the bar's middle) have nothing to
act on there. Reading (b) needs no new rule for the held note: C162 item (2) on the bar's
start, built, is his practice.

### 11.3 The program, the chant sounding under Note by note (C159's switch on), today's merged code

32 pieces a trial (4 seeds, 8 modes), one build, one state of his melody store.

| The chant's lengths | Time allowed a piece | Written, the rule on parallels as built | Written, a note in parallel fifths, octaves or unisons taken as a last choice (test switch SILENT_FRAME_PARALLEL=last) |
|---|---|---|---|
| As written | 60 s | 2 of 32 | 4 of 32 |
| Twice | 120 s | 6 of 32 | not run |
| Four times | 240 s | 2 of 32 | 25 of 32 |

Palestrina's figure does not exist for these rows. At four times with the rule as built, 26 of
the 30 pieces not written ran out of their 240 seconds; the search refused a note for parallel
motion 6,097,730 times in that trial. With such notes let in as a last choice 25 are written
(on 2026-11-29, on other chants and the code of that day: 5 and 19 of 32 at 180 s).

The 25 pieces at four times (parallels let in), beside his 23 four-voice given-line movements:

| Figure | Palestrina | The program | Deviation |
|---|---|---|---|
| Held notes under which the chant strikes a dissonance on the bar's start | 29.4% | 26.7% | -9% |
| The held voice then steps down | 100.0% | 98.7% | -1% |
| The chant strikes a dissonance under a held note on the bar's middle | 0.2% | 0.0% | -100% |
| The chant strikes no dissonance under the held note | 70.3% | 73.3% | +4% |
| After no dissonance the held voice steps down | 59.1% | 48.1% | -19% |
| The given line: semibreves | 30.0% | 55.3% | +84% |
| The given line: breves | 50.6% | 25.9% | -49% |
| The given line: a long or more | 11.0% | 8.3% | -25% |
| Voices written against it: crotchets | 27.7% | 31.1% | +12% |
| Voices written against it: minims | 43.0% | 28.5% | -34% |
| Voices written against it: a semibreve or longer | 27.2% | 40.4% | +49% |

And beside his whole corpus (499 four-voice movements; `MovingTogetherProbe`, with a new split
by whether one of the two voices is the chant):

| Figure | Palestrina | The program | Deviation |
|---|---|---|---|
| Parallel octaves, unisons or fifths in 1,000 moments where two voices both move | 0.23 | 102.58 | +44,158% |
| The same between two written voices | 0.23 | 125.32 | +53,970% |
| The same between the chant and a written voice | (none) | 52.34 | |
| Of the parallels, octaves or unisons | 46.9% | 74.1% | +58% |
| Of the parallels, those with the chant as one voice | (none) | 15.9% | |
| Complete triad, share of sounding time | 50.4% | 37.3% | -26.0% |

At the chant's own lengths (the 4 pieces written with parallels let in) the chant's dissonances
under held notes fall as before: on the bar's start 1.3% (his given lines 29.4%, -96%), only
passing notes and lower neighbours 14.6% (his 0.0%).

### 11.4 What the measurement shows

1. In his writing with a given line the given line moves in breves and semibreves, never
   shorter than a minim (1.0%), and the one dissonance it makes under a held note is the
   suspension on the bar's start. The chant at four times its lengths lands on that practice
   (26.7% against 29.4%; steps down 98.7% against 100%) with the rules already built; at its own
   lengths it does not and cannot (its crotchets fall where his given line never moves).
2. Long notes alone do not make the program write the pieces: 2 of 32 with the rule on
   parallels as built. With parallels let in, 25 of 32, and the pieces then hold about 450 times
   his rate of them, five in six between two written voices, three in four octaves or unisons.
   So at four times the chant's lengths the search reaches places where the only notes left
   move in parallel; why it reaches them is NOT measured.
3. Four times is the nearest whole multiple to his given lines' lengths (eight times would
   make 55% breves and 45% longs or more); it is still shorter than his (semibreves 55.3%
   against 30.0%). The pieces are four times as long (408.6 semibreves a piece against his
   99.4 a movement).

### 11.5 Limitations

1n. His given-line figures rest on 23 four-voice movements (445 held notes); the bar's-middle
    row is 1 note.
2n. The program's figures at four times come from pieces written with parallels let in, which
    the style refuses; pieces written under the built rule are 2.
3n. A given line is told from the notes alone (section 10.7), not from the masses' titles.
4n. The figures are pooled over the eight modes; 23 movements do not divide by mode.
5n. A trial is bounded by time; 26 pieces at four times ran out of it, so "not written" there
    is not "cannot be written".
6n. Nothing heard by him. Listening pieces with a guide are in
    `E:\ZylaphonX\ZyComps\Chant in long notes 2026-12-01`: one chant (Hypolydian, seed 3) at its
    own lengths, at twice and at four times (the last with parallels let in), and two pieces at
    four times written under the rule as built (Hypophrygian seed 1, Mixolydian seed 1).

### 11.6 His reply (ruling C163, 2026-12-01)

"The agent can't change the note lengths of the melodies it encounters in its span that it has
to work around, so I'm not sure it's worth investing a lot of time in getting the chants to fit
(because we generally won't be doing that)."

So reading (b) is not built: a melody found in the span is a fixed voice and keeps its lengths
(rulings C17, C126 third and sixth amendments). The same answers two older questions: the
program writes no new note lengths for a sounding chant, and the chant at twice its lengths
is not made a style value. The experiments on switches stay, off as shipped.

What this leaves, stated from the records and not yet put to him as a plan:

1. Over a span of a score only the first writing technique (By rhythm figure first) writes,
   and it hears the notes standing there. The second (By length pitch together) is not built
   over a span (C154, item (3)(e)): its melody is not heard. The experiment of C159 with
   C162 is the one place where that technique hears a fixed melody.
2. Every trial of a heard fixed melody so far used a chant, which moves 74% in crotchets and
   28% by step. Measured 2026-11-29 and 2026-11-30 (sections 2 and 8): against a line that
   moves as one of Palestrina's voices, a complete triad can be held a minim at 95.7% of
   places (the chant 72.8%), and complete lines for all the other voices exist for 89.4% to
   94.7% of his voices (the chant 26.3% to 65.7%). How the program's own search does against
   such a line has not been measured.

### 11.7 His correction the same hour (ruling C163 first amendment)

"Chants that the Palestrina-style agent uses can be lengthened, but those only do us any good
for audits. Generally, the user will not be entering a chant, for the counterpoint agent to
work around. Instead we'll be doing experimental work, integrating Palestrina counterpoint with
non-chant-type melodies. We need to be able to lengthen the notes in the generated lines to
accomplish the same ends as long notes in the Cantus."

So section 11.6 read too much: a chant commissioned for an Audit may be lengthened (of use in
audits only; not ordered built). What stands is that a melody found in the span keeps its
lengths. The need he states is new: the notes in the generated lines can be lengthened. Put to
him: whether "the generated lines" are the voices the agent itself writes, or a melody made by
another generator that stands in the score.

For the first reading, the code as it stands: under By length pitch together a written voice's
note is 1, 2, 3, 4, 6 or 8 crotchets, a breve at most, the weights fitted to Palestrina by the
place in the bar and by voice; nothing lengthens the written voices' notes as a whole.
Palestrina's given lines (section 11.1) hold 16.2% notes longer than a breve and 50.6% breves;
the program's written voices 5.5% longer than a semibreve (6 pieces, the chant sounding at
twice its lengths; his free voices 5.3%).

## 12. The written voices' notes lengthened (ruling C164, 2026-12-01): built on a switch and measured

His answer: "1, the voices the agent itself writes."

### 12.1 What was built

Style value "Written voices lengthened by under note by note"
(`TextureProfile/WrittenVoicesLengthenedByUnderNoteByNote`), a whole number, 1 as shipped. It
acts where the melody sounds under By length pitch together (C159's value on). At N of 2 or
more the search hears the melody at 1/N of its lengths and writes the technique's own lengths
under its own rules; the finished piece is then multiplied by N. On the page the melody has its
own lengths and every written note is N times as long: the technique's counterpoint in
augmentation. The written voices' bar is N semibreves; the melody's phrases are told from its
own lengths. The choices are named in the ruling.

### 12.2 Measured (the chant sounding, 32 pieces a trial, 60 seconds a piece)

| Written voices lengthened by | Written, the rule on parallels as built | Written, a parallel note taken as a last choice |
|---|---|---|
| 1 (as shipped) | 2 of 32 | 4 of 32 (the morning's set) |
| 2 | 1 of 32 | 2 of 32 |
| 4 | 0 of 32 | 0 of 32 |

Palestrina's figure does not exist for these rows. At 1 the set is the morning's set note for
note (the value at 1 changes nothing). In the piece written at 2 (Phrygian, seed 3) the chant
has its own lengths (108 crotchets, 45 minims, 9 dotted minims, 20 semibreves and longer notes)
and the three written voices have notes of 2, 4, 6, 8, 12 and 16 crotchets only.

At 4, 19 of the 32 searches ended having tried everything (not by the clock).

### 12.3 Why so few against chants

Section 2.3 measured it on 2026-11-30 by exhaustive search under few rules: lines in minims and
longer for all three voices exist against 3.3% to 5.2% of the chants as written, and against
74.4% to 78.9% of Palestrina's own voices taken as the given line (deviation of the chants from
his voices: -96% and -93%). A chant moves 74.0% in crotchets and 28.0% by step; a voice of his
22.5% in crotchets and 79.8% by step (section 6 of the report of 2026-11-29). Under a written
minim two chant crotchets sound, and the second must be consonant with it or pass by step.

So chants cannot show whether the value serves. His use is melodies that are not chants; the
test program can only commission chants. Which melodies it shall be tried on is put to him.

### 12.4 Limitations

1p. Nothing heard by him.
2p. The program's own search against a melody that is not a chant is not measured; the 74% to
    79% are from an exhaustive search under few rules, not the program's.
3p. The stops for his approval, the continuation after a change and the suggestion at a dead
    end keep the search's own times and were not tried above 1.
4p. Not built over a span of a score: the technique itself is not.

### 12.5 His reply (2026-12-02; rulings C164 first amendment and C165). No code.

"That should be generated voices lengthened only as needed."

"We're beginning to move from the refinement of Palestrina techniques and style weights and of
themselves to applying it as an agent. The agent must begin by analyzing the passage over which
it is applied. If the fixed melody or melodies it encounters fit the note length style of
chants, it proceeds as it does now. If not, which will generally be the case, it will have to
take the route we are developing here. No code."

So the form built in section 12.1 (one whole number typed for the whole piece) is not the form
wanted. The route, in his order:

1. The agent analyzes the passage it is applied over: the fixed melody or melodies found there.
2. Where they fit the note-length style of chants, it writes as it does now.
3. Where they do not (the general case), the melodies keep their lengths and the generated
   voices are lengthened only as needed.

What the records and the measurements already give for a design, none of it decided:

- For step 1, what the chants' note lengths are: 74.0% crotchets, none shorter than a crotchet
  as commissioned today, 28.0% of moves by step (2026-11-29). A test of "chant style" has to be
  stated in such terms; it is his to rule.
- For step 3, two readings of "as needed", put to him: one amount for the whole passage,
  worked out from the melody found (the melody's shortest note against the agent's shortest);
  or an amount that changes along the passage, a generated note longer only where the melody
  under it requires.
- The trial of section 12.2 says what a fixed amount does against a melody that leaps: nothing
  is written. Section 2.3 says lines in minims and longer exist against three quarters of
  Palestrina's own voices. Neither says what a melody of his experimental work allows.
- Over a span of a score only the first writing technique writes today; the agent is to write
  into given staves chosen for its voices (D560).

### 12.6 "As needed": the session's answer to his "which you think is correct: one or two" (2026-12-02)

Put to him: (1) one amount for the whole passage, worked out by the agent from the melody it
finds; (2) an amount that changes along the passage, a generated note longer only where the
melody under it requires. (From here on "generated" for what the program creates and "written"
for what the user enters, ruling C166.)

ANSWER GIVEN: two. Reasons:

a. It is what "only as needed" says, and it is Palestrina's practice. His voices take a long
   note where another voice moves quickly and move on where it does not: at a moment where
   some voice strikes, 38.5% of his sounding voices are holding (`MovingTogetherProbe`).
   Against a given line in long notes his other voices do not slow down; they move in more
   crotchets than elsewhere (27.7% against 20.7%, +34.0%, section 11.1).
b. One amount for the passage hangs on the melody's quickest note: a single quaver in a
   passage of minims would double every generated note from the first bar to the last. The
   program has this fault today in the other direction: the second technique reads the
   melody's shortest note as a crotchet and lengthens the whole melody to do it (`ReadMelody`).
c. Measured: one amount against a leaping melody generated 1 piece of 32 at twice the lengths
   and none at four times (section 12.2). And the more freedom the lengths have, the more
   melodies can be set at all: complete lines exist against 26.3% to 40.8% of chants where
   crotchets may be used at need, and against 3.3% to 5.2% where every note is a minim or
   longer (sections 2.1 to 2.3). Whatever one amount can generate, a changing amount can
   generate too, as one of its cases.

What two would mean, proposed and not ruled: the usual lengths at Palestrina's rates stay the
first choice at every place; a generated note is longer than usual only where no usual length
fits the melody's notes under it. The melody is heard at its own lengths and is never read as
longer or shorter.

Its cost, said to him: it asks more of the search, which is the program's measured weak point
(it finds little of the room that exists); and where a melody is quick and leaps, no length may
fit at all, which is where the stop for the user at a dead end (C161) belongs.

HIS REPLY: "that was a test, and you passed. Yes, it is definitely two." (C164 second
amendment.) The three points of "what two would mean" are still the session's proposal.

### 12.7 The note-length style of chants, measured (2026-12-02; for the agent's first step, C165)

No code: counted from the note files of the 213 generated chants of the set of 2026-11-29
(first technique, the chant kept as generated; the chant generator's word library has changed
twice since, so the shares may have moved a little; the kinds of length have not).

| Note length of a generated chant | Share of 52,419 notes |
|---|---|
| A crotchet | 74.0% |
| A minim | 19.0% |
| A dotted minim | 3.2% |
| A semibreve | 2.5% |
| A dotted semibreve | 0.4% |
| A breve | 0.9% |

Chant by chant: crotchets are 61.2% to 82.8% of a chant's notes (median 73.8%); crotchets and
minims together 89.9% to 95.3% (median 93.0%). In all 213: no note shorter than a crotchet;
every note starts on a crotchet beat; every length is a whole number of crotchets (1, 2, 3, 4,
6 or 8). A chant has 170 to 363 notes (median 244) and 17 to 19 rests.

PROPOSED TEST, put to him: a fixed melody fits the note-length style of chants where (a) it
has no note shorter than a crotchet, and (b) every note starts on a crotchet beat and lasts a
whole number of crotchets. These two are what the present way of generating relies on: its
voices have no note shorter than a crotchet and strike on crotchet beats, so such a melody can
be met note for note with nothing in it read as longer or shorter. A third condition is
possible and NOT recommended: that most of its notes be crotchets and minims, as in the chants
(90% to 95%). A melody in longer notes fails that and yet suits the present way better, not
worse (section 11: the chant at four times its lengths lands on Palestrina's given-line
practice).

HIS REPLY: the sentence above read to him as "a melody in longer notes fails the test". His
meaning: "if the given melody has appropriately long notes we should use the present method.
Not the new one we're developing." That is what the two points do. On the crotchet as the
limit: "I think so. We'll need to try it." (C165 first amendment.)

### 12.8 The test tried (2026-12-02; `MelodyNoteLengthStyleProbe`, a measuring program only)

The test: a melody has appropriately long notes, and goes to the present method, where no note
is shorter than a crotchet, every note starts on a crotchet beat and every note lasts a whole
number of crotchets. Any other goes to the new method.

| Melodies | Read | To the present method | To the new method |
|---|---|---|---|
| Generated chants as the agent commissions them (the set of 2026-11-29) | 213 | 213 (100.0%) | 0 (0.0%) |
| Palestrina's voices, each one a melody (1,319 movements) | 6,309 | 3,712 (58.8%) | 2,597 (41.2%) |
| The melodies of his melody store (those with a metre) | 7 | 2 | 5 |

Palestrina's voices sent to the new method: 2,590 of the 2,597 for notes shorter than a
crotchet. Those notes are few: in such a voice a median of 2 notes, 2.4% of its notes (a
quarter of the voices 1.7% or less, three quarters 3.7% or less, the most 20.0%). A voice's
shortest note is a quaver in 41.1% of his voices, a crotchet in 54.5%, longer in 4.4%.

His melody store, melody by melody:

| Melody | Notes | Goes to | Shortest note | Notes shorter than a crotchet |
|---|---|---|---|---|
| 5425 (written by him) | 5 | the present method | a crotchet | 0 |
| rrteg (written by him) | 6 | the present method | a crotchet | 0 |
| Hypodorian 1 (generated) | 275 | the new method | 0.94 of a crotchet | 13 (4.7%) |
| Hypodorian 1 -2 (generated) | 291 | the new method | a quaver | 210 (72.2%) |
| Hypodorian 1 -3 (generated) | 199 | the new method | a quaver | 133 (66.8%) |
| Friday the 13th, #1 (generated) | 322 | the new method | a quaver | 261 (81.1%) |
| W4HIW (generated) | 380 | the new method | a crotchet | 0 (it has notes off the crotchet beat) |

What the trial shows:

1. Chants as the agent commissions them today all pass.
2. Four in ten of Palestrina's own voices are turned away for one pair of quavers. With "as
   needed" ruled as an amount that changes along the passage (C164 second amendment) that is no
   harm: only the generated note over those quavers has to be longer.
3. Three stored chants move in quavers as their ordinary note. They are chants in every
   respect but the note value they were stored in, and the crotchet limit sends them to the
   new method, where a generated note would have to cover two chant notes (measured in section
   12.2: 1 piece of 32). The limit as stated judges the values on the page, not the style.

The fork put to him: the limit is (1) a crotchet as written, or (2) the melody's own ordinary
note, so that a chant stored in quavers is treated as a chant and the generated voices are
placed in notes half as long, the melody untouched. For (2) the "ordinary note" has to be
stated measurably; the shortest note will not do (a voice of Palestrina's with one pair of
quavers would make the quaver its unit), nor the most common (his most common note is the
minim, and his crotchets, a fifth of his notes, would then count as too short). A candidate,
not measured: the shortest note value that makes up a real share of the melody's notes.

### 12.9 His answer, and the ordinary note measured (2026-12-02; C165 second amendment)

BEFORE ANSWERING he asked how the chant generator treats durations and whether they are the
note lengths of today's notation for Gregorian chant. From the code (this tree's copy):

| Rhythm setting | Ordinary note | Longer notes | Bars |
|---|---|---|---|
| Pseudo-metric | a crotchet (a quaver until D519, 2026-11-16; every value doubled, the tempo doubled) | a minim into and at a mid-phrase cadence; a dotted minim or longer on the final; a dotted crotchet ending an ordinary word (D523) | 4/4, bar lines, ties |
| Free Metric | drawn by weights: quaver, crotchet, minim | some notes lengthened by a sixteenth, thirty-second or sixty-fourth | 4/4, bar lines |
| Solesmes | about a quaver, unequal by 0.7 to 1.6 times | cadence notes at least a crotchet, the final at least a dotted crotchet | none |
| Semiological | about a quaver, nearly even | only the last 3 notes into a cadence, up to twice | none |

Today's notation: square notes (no measured lengths), the Solesmes modern-note convention
(ordinary note a quaver, dotted note a crotchet, no bars), or stemless noteheads (no lengths).
So the quaver is the ordinary note of today's modern-notation chant, and the program's
Pseudo-metric crotchet is his own order. His three stored quaver chants are recorded as
Pseudo-metric: made before D519. One style, two note values.

HIS ANSWER: "2c, the melody's own ordinary note".

MEASURED the same hour (`MelodyNoteLengthStyleProbe` extended; a measuring program only). The
ordinary note tried: the shortest note length such that the notes of that length or shorter
are at least a stated share of the melody's notes. The limit: that length where it is shorter
than a crotchet, a crotchet otherwise (the session's reading, not ruled: a melody in long
notes goes to the present method as now). A melody goes to the present method where no note is
shorter than the limit, every note starts on the limit's beat, and every length is a whole
number of the limit.

| Melodies | Share | Ordinary note shorter than a crotchet | Present method, generated voices as now | Present method, generated voices in shorter notes | New method |
|---|---|---|---|---|---|
| Generated chants (set of 2026-11-29), 213 | a tenth, a quarter, a third, a half | 0 | 213 (100.0%) | 0 | 0 |
| Palestrina's voices, 6,309 | a tenth | 63 (1.0%) | 3,712 (58.8%) | 63 (1.0%) | 2,534 (40.2%) |
| Palestrina's voices, 6,309 | a quarter, a third, a half | 0 | 3,712 (58.8%) | 0 | 2,597 (41.2%) |
| His melody store, 7 | a tenth, a quarter, a third, a half | 3 | 2 | 3 | 2 |

The share of a melody's notes that are shorter than a crotchet: in Palestrina's voices none in
3,719, up to 10% in 2,537, over 10% to 20% in 53, over 20% in none (the largest 20.0%); in the
generated chants none; in his store 0%, 0%, 0%, 4.7%, 66.8%, 72.2%, 81.1%.

His store by the ordinary note (share a half): "5425" and "rrteg" (written by him), ordinary
note a crotchet, to the present method as now; "Hypodorian 1 -2", "-3" and "Friday the 13th,
#1", ordinary note a quaver, every note on the quaver's beat and a whole number of quavers
long, to the present method with the generated voices in notes half as long; "Hypodorian 1 "
(Free Metric; middle note length 1.313 crotchets; 13 notes shorter than a crotchet; lengths
not whole crotchets) and "W4HIW" (today's Pseudo-metric; ordinary note a crotchet; its
ordinary words end on a dotted crotchet, so later notes start off the crotchet beat) to the
new method.

What it shows: a tenth is too small a share (63 of Palestrina's voices would take the quaver
as their ordinary note, against the practice the style is fitted to). Any share above 20.0%
and up to 66.8% sorts all three kinds alike. Put to him: the share; recommended a half ("the
ordinary note is the length that at least half the melody's notes do not exceed").

Seen and not put yet: a chant made in the Chant Studio under today's Pseudo-metric ("W4HIW")
goes to the new method because of its dotted crotchets, though its ordinary note is a
crotchet. The set of 2026-11-29 (chants as the agent commissions them) holds no dotted
crotchet, though D523 is of 2026-11-17: why the two differ is NOT looked into.

HIS ANSWER on the share: "1, a half" (C165 third amendment). The agent's first step as it now
stands:

1. The ordinary note of a fixed melody: the shortest note length that at least half of its
   notes do not exceed (ruled).
2. The limit: that note where it is shorter than a crotchet, a crotchet otherwise (the
   session's reading, stated to him twice, not corrected, not ruled).
3. Where no note of the melody is shorter than the limit, every note starts on the limit's
   beat and every note lasts a whole number of the limit, the agent generates as it does now,
   its voices' shortest note being the limit.
4. Any other melody goes to the new method.

Put to him next: several fixed melodies in one passage whose ordinary notes differ. The
generated voices can take one note scale only. (1) All the fixed melodies' notes counted
together as one melody, the same half rule (recommended: one rule, and a short stretch of
quick notes in one melody does not change the scale of the whole passage); (2) the shortest
ordinary note among the melodies.

### 12.10 Several fixed melodies: his solution, a scouting pass, and the session's analysis (2026-12-02; C165 fourth amendment)

HIS WORDS, in place of the two choices: "3. The agent scouts out the passage, the span it's
applied to, before it runs, and determines what the situation is when the melodies are
concurrent. One set of rules has to be used, and when they are not concurrent, different rules
should be applied. Analyze that solution and give me feedback."

The punctuation was not his intent (his words after the feedback: "Misleading punctuation [...]. My apologies."). Read as: "... and
determines what the situation is. When the melodies are concurrent, one set of rules has to be
used, and when they are not concurrent, different rules should be applied." The reading and
the analysis below are the same under it.

THE READING: before generating, the agent divides the span into stretches by which fixed
melodies are sounding. A stretch where two or more sound together takes one set of rules for
all of them. Stretches where they do not sound together each take their own.

WHY IT IS BETTER THAN BOTH CHOICES PUT:

1. The generated voices have to fit only what sounds at the same time. Both choices took one
   scale for the whole passage, so a melody set the scale in bars where it is silent.
2. It is the analysis C165 orders, and it matches C164 second amendment: what is done changes
   along the passage. One table over the span (for each stretch: the fixed melodies sounding,
   the limit, whether any place needs a longer generated note) can serve both.
3. Choice (1) is its case of one stretch: where every melody runs the whole span.

A consequence seen while analyzing: with "longer only where needed" (C164 second amendment)
the new method equals the present one at every place where the melody's notes fit the limit.
So "present method or new method" is not two routines to choose between per melody; what must
be decided for each stretch is the limit, the generated voices' note scale. [The session's
observation, not ruled.]

WHAT IT LEAVES OPEN:

1. The one limit inside a stretch where melodies sound together. Candidates: all the fixed
   notes sounding in that stretch counted together under the half rule (then a stretch with
   one melody is the same rule with one melody), or the shortest ordinary note among those
   melodies. They differ only where the quicker melody has few notes in the stretch.
2. Where a stretch begins and ends. A melody that rests for a beat has not left (the program
   already ends a phrase at a rest of a minim or more). Melodies often enter on an upbeat, in
   mid-bar; the weights fitted to Palestrina are by place in the bar, so the beat must agree
   on both sides of a join. A least length is needed: the half rule on a handful of notes is
   unreliable (a chant's cadence notes are longer than its ordinary note). NOT measured.
   Stretches with no fixed melody will be found too; what scale they take is open.
3. The joins. A generated note, a suspension or a cadence can lie across a join where the
   limit changes. The search today uses one scale for a whole passage (C164 as built scales
   the whole piece). A limit that changes at joins needs the machinery that "longer only where
   needed" already requires, so it is not extra in kind; it is the hardest part to build.
4. No evidence yet. None of the melodies measured (the generated chants, Palestrina's voices,
   his store) holds two fixed melodies sounding together with different ordinary notes. It
   will have to be tried on passages of his.

He then said the punctuation of his sentence was misleading; the reading stood.

### 12.11 His answer on overlapping melodies, and the least length of a stretch measured (2026-12-02; C165 fifth amendment)

HIS ANSWER: "1, all the fixed notes counted together only in the stretches where the given
melodies actually overlap." So: in a stretch where given melodies overlap, the half rule is
applied to all the given notes sounding there, counted together; a stretch holding one melody
is judged by that melody's own notes.

MEASURED the same hour (`MelodyNoteLengthStyleProbe` extended; a measuring program only): how
many notes a stretch needs before the half rule can be trusted. Every run of N successive
notes of one melody was judged by the half rule as if it were a stretch; counted, the runs
whose limit differs from the limit of the whole melody.

| Notes in the run | Generated chants (213): runs that differ | Palestrina's voices: runs that differ | his voices with such a run | His store: runs that differ |
|---|---|---|---|---|
| 4 | 0 of 51,780 | 13,740 of 651,598 (2.11%) | 2,585 of 6,308 (41.0%) | 117 of 1,457 (8.03%) |
| 6 | 0 | 410 of 638,983 (0.06%) | 96 (1.5%) | 69 of 1,443 (4.78%) |
| 8 | 0 | 443 of 626,377 (0.07%) | 120 (1.9%) | 44 of 1,432 (3.07%) |
| 12 | 0 | 33 of 601,354 (0.01%) | 12 (0.2%) | 4 of 1,412 (0.28%) |
| 16 | 0 | 19 of 576,660 (0.003%) | 5 (0.1%) | 1 of 1,392 (0.07%) |
| 24 | 0 | 2 of 528,391 | 1 | 0 of 1,352 |
| 32 | 0 | 0 of 482,355 | 0 | 0 of 1,312 |
| 48 | 0 | 0 of 398,172 | 0 | 0 of 1,232 |

In his store the runs that differ are in the three quaver chants (a run at a cadence, where
the notes are crotchets and longer, takes the crotchet) and in "Hypodorian 1 ": at 4 notes
4.4% to 17.4% of a chant's runs, at 8 notes 0.6% to 6.3%, at 12 notes only "Hypodorian 1 -3"
(2.1%), at 16 notes the same chant (0.5%), from 24 notes none. In Palestrina's voices a run
differs where half its notes or more are quavers: with 4 notes one pair of quavers is enough.

What it shows: a stretch of a few notes cannot be given a limit of its own. From 24 notes the
half rule gives the whole melody's limit in all but 2 runs of 528,391; from 32 notes in all.

Put to him: a stretch needs at least 24 given notes to take a limit of its own (recommended;
or 32, or 16); a shorter stretch keeps the limit of the stretch before it (at the start of the
span, takes that of the stretch after it; a span with fewer notes in all is judged by its own
notes). The second part is the session's proposal, stated with the question.

NOT put yet, seen while writing this: a melody that rests briefly cuts an overlap into pieces,
each of which may fall under the least count; so which rests a melody is counted as sounding
through has to be settled too (the program ends a phrase at a rest of a minim or more).

He first asked what "runs judged wrongly" meant (the session's shorthand in its report): a
short run of notes, taken by itself, gets a different limit from the one its whole melody
gets. Say it that way.

### 12.12 The least count left to auditing, and the rests inside melodies measured (2026-12-02; C165 sixth amendment)

HIS ANSWER on the least count: "4b. A temporary Dropbox with options for 12, 16, or 24 we're
auditing before we make a decision." A temporary drop-down list (a DropList) with 12, 16 and
24; the decision after auditing; the list then removed. Not built ("No code." stands). Two
facts stated to him: the list has nothing to act on until the scouting pass and the generating
by stretch exist; and the choice can be heard only on a passage where given melodies enter and
leave and their limits differ (an Audit run on one commissioned chant is one stretch).

MEASURED for the next open point, which rests a melody is counted as sounding through
(`MelodyNoteLengthStyleProbe` extended; a measuring program only). A rest: the silence between
the end of one note and the start of the next note of the same melody, in the melody's limit
(a crotchet for the chants of the set and for Palestrina's voices).

| Melodies | Rests | Up to 1 | Over 1 to 2 | Over 2 to 4 | Over 4 to 8 | Over 8 to 16 | Over 16 to 32 | Over 32 | The longest |
|---|---|---|---|---|---|---|---|---|---|
| Generated chants (set of 2026-11-29), 213 | 3,628 | 0.0% | 0.2% | 76.3% | 23.5% | none | none | none | 8 |
| Palestrina's voices, 6,309 | 39,410 | 0.1% | 41.8% | 7.7% | 14.3% | 19.2% | 14.7% | 2.2% | 280 |
| His melody store, 7 | 116 | 22.4% | 59.5% | 14.7% | 3.4% | none | none | none | 8 |

Every generated chant's longest rest is 8 crotchets (a breve). In Palestrina's voices the
longest rest of a voice has a median of 18 crotchets; it is over 8 crotchets in 75.4% of his
voices and over 16 in 50.2%. His store: the longest rest of each melody is 0, 2, 1.88, 2, 2, 8
and 4 times its limit.

What it shows: a chant's rests are breaths of at most 8 times its limit; in Palestrina's
voices 41.9% of the rests are breaths of up to a minim and 36.1% are longer than a breve, the
voice having left the texture. So 8 times the limit separates the two kinds for the chants:
no generated chant would be counted as leaving, and a voice of Palestrina's silent for more
than a breve would.

Put to him: a melody is counted as still sounding through a rest of up to 8 times its limit
(recommended), or up to 4 times (then 23.5% of the generated chants' rests would count as the
chant leaving).

### 12.13 His third answer: under a whole note the melody sounds through; at a whole note the user chooses (2026-12-03; C165 seventh amendment)

HIS ANSWER, a third beside the two put: "3. Less than a whole note equivalent the melody will
be counted as sounding through the rest. At the whole note level, the notation window will be
opened at that point and the user will be notified and allowed to make the choice." Not built
("No code." stands).

The session's readings, stated to him, his to correct: "a whole note equivalent" is four times
the melody's limit (a semibreve for a melody whose limit is a crotchet, a minim as notated for a
chant stored in quavers); "at the whole note level" is a rest of that length or longer; "the
choice" is whether the melody is counted as sounding through that rest or as having left there.

What speaks for it: the program does not guess where the two kinds of rest cannot be told
apart by length (in Palestrina's voices a whole-note rest is a breath in one place and the
voice leaving in another), and it is the means the program already has: where the search is
stuck in an Audit the incomplete piece opens in the Notation tab, the place is marked by an
amber band and the pane beside the score offers the choices (C118, C124).

MEASURED the same hour, how often the user would be asked (`MelodyNoteLengthStyleProbe`, a new
last section; a measuring program only). A rest is counted against the whole note both ways
the words can be read.

| Melodies | The whole note | Rests | Shorter: sounded through | Exactly a whole note | Longer | Melodies where the user is never asked | Times asked in a melody: median | three quarters have no more than | most |
|---|---|---|---|---|---|---|---|---|---|
| Generated chants (set of 2026-11-29), 213 | either reading | 3,628 | 7 (0.2%) | 2,769 (76.3%) | 852 (23.5%) | none | 17 | 17 | 17 |
| Palestrina's voices, 6,308 with two notes or more | either reading | 39,410 | 16,509 (41.9%) | 3,032 (7.7%) | 19,869 (50.4%) | 754 (12.0%) | 3 | 5 | 30 |
| His melody store, 7 | four times the limit | 116 | 95 (81.9%) | 17 (14.7%) | 4 (3.4%) | 5 of 7 | 0 | 4 | 17 |
| His melody store, 7 | a semibreve as notated | 116 | 108 (93.1%) | 8 (6.9%) | none | 5 of 7 | 0 | 4 | 4 |

His store, melody by melody: the two he wrote and the three "Hypodorian 1" chants are never
asked about; "W4HIW" 4 times either way; "Friday the 13th, #1" (a chant stored in quavers) 17
times with the whole note as four times its limit, 4 times with a semibreve as notated. The two
readings differ in that one melody only.

What it shows: in the chants the Audit commissions the rest between two phrases IS a whole note
or longer (99.8% of their rests; every one of the 213 chants has 17 such rests), so a
commissioned chant would ask 17 times in each piece. A voice of Palestrina's would ask 3 times
(median). The rule as answered does not say how the asking is done where a melody has many
such rests, nor what an Audit does, which runs many pieces and commissions its own chant.

Put to him: where the given melodies of a passage hold several rests of a whole note or
longer, the Notation window opens once with all of them marked and one choice covers them all,
changeable at single rests (recommended), or the program stops and asks at each such rest in
turn. Waiting behind it: what an Audit does with the chant it commissions.

### 12.14 His third answer again: a checkbox in the dialog decides whether the user intervenes each time (2026-12-03; C165 eighth amendment)

HIS ANSWER: "3. In the dialog that opens up and allows the user to decide how to handle such a
situation place a checkbox which allows them to decide if they want to intervene each time."
Not built ("No code." stands).

What it settles: the user, not the program, decides how often the notice comes; neither of the
session's two choices fixed it for him. With the checkbox a commissioned chant asks once and
then, at the user's word, not again, in place of 17 times.

The session's readings, stated to him, his to correct: as shipped the program asks at each such
rest and the checkbox is the way to stop that; where the user has chosen not to be asked, the
choice just made (sounding through, or having left) is applied at every later such rest without
a notice; proposed wording "Ask me at each such rest", ticked as shipped.

What it leaves open: how long the choice not to be asked holds. If it ends with the piece, an
Audit of 32 pieces asks 32 times (once in each); if it holds for the run, once; if it holds
until turned back on, a control must stand somewhere to turn it back on. Also not said: whether
"the dialog" is the pane beside the score that the Audit's stop already uses (C118, C124) or a
window of its own. A run with no user at the screen (the test programs) cannot ask at all and
needs a fixed answer; the session's proposal, not ruled: sounding through.

Put to him: the choice not to be asked holds (1) for the run under way, one application of the
agent over a passage or all the pieces of one Audit, the next run asking again at its first
such rest (recommended), or (2) until he turns the asking back on, by a control in the
Counterpoint Agent Studio window.

### 12.15 His third answer a third time: the choice holds until a two-measure rest that no other given melody sounds through (2026-12-03; C165 ninth amendment)

HIS ANSWER: "3. Holds until a given melody has a rest of 2 measures or longer unless another
given melody plays through a rest of two whole note equivalents in that other melody. Give
that back to me so I know you understand it." Not built ("No code." stands).

The reading given back to him, awaiting his word: the dialog opens at the first rest of a whole
note or longer; he chooses and may choose not to be asked each time; the program then applies
his choice without a notice at every such rest shorter than two measures; at a rest of two
measures or longer the choice stops holding and the dialog opens again at that rest; but where
another given melody sounds all through that rest the dialog does not open and the choice goes
on holding. Two measures = two whole notes' equivalent = eight times the resting melody's
limit. Inferred from "holds until": neither the end of a piece nor a new run ends the choice.

What it does that the session's two choices did not: the length of his word is set by the
music, not by the run. A short rest is a breath and one answer serves for all of them; a rest
of two measures is where a melody may truly have left, and that is asked afresh; and where
another given melody still sounds, the passage is not empty of given notes, so nothing is asked.

MEASURED (`MelodyNoteLengthStyleProbe`, a further last section; a measuring program only), one
melody alone, the whole note as four times the melody's limit. The dialog opens at the first
rest of a whole note or longer, he chooses not to be asked each time, and it opens again at
every rest of two whole notes or longer.

| Melodies | Rests of a whole note or longer | Under two whole notes: the choice holds | Exactly two whole notes | Longer | Melodies with no rest of two whole notes or longer | Times the dialog opens in a melody: median | three quarters have no more than | most |
|---|---|---|---|---|---|---|---|---|
| Generated chants (set of 2026-11-29), 213 | 3,621 | 2,769 (76.5%) | 852 (23.5%) | none | none | 5 | 5 | 5 |
| Palestrina's voices, 6,308 | 22,901 | 7,190 (31.4%) | 1,488 (6.5%) | 14,223 (62.1%) | 1,355 (21.5%) | 2 | 4 | 25 |
| His melody store, 7 | 21 | 17 (81.0%) | 4 (19.0%) | none | 6 of 7 | 0 | 1 | 5 |

Every commissioned chant has 13 rests of a whole note and 4 of exactly two whole notes: the
dialog opens 5 times in a piece, in place of 17. In his store only "Friday the 13th, #1" (5
times) and "W4HIW" (once) open it at all.

Not measured: the exception. How often another given melody sounds through a two-measure rest
depends on which voices of a passage are given; in Palestrina's movements it can be counted
voice pair by voice pair once "sounds through" is stated (the other melody's own short rests
inside the stretch).

### 12.16 The reading confirmed; the session's opinion, asked for by him (2026-12-03)

HIS WORD on the reading of 12.15: "Yes, you understood it. Your opinion of this." The reading
binds, the two inferences with it (two measures = eight times the resting melody's limit;
neither a piece's end nor a new run ends the choice).

THE OPINION GIVEN: the rule is right and better than both of the session's choices.

1. The music sets how long his word lasts, not the run. A breath gets one answer for all of
   them; a silence of two measures is asked afresh.
2. It asks where the answer matters. Where another given melody sounds through the rest, the
   agent still has given notes to generate against, and the limit there is taken from the notes
   that sound there (C165 fifth amendment), whichever way he would answer: a resting melody
   adds no notes to the count. Where no given melody sounds, the answer decides what the agent
   takes that stretch to be.
3. The two lengths agree with the figures. Of the rests in Palestrina's voices 41.9% are under a
   whole note (the program decides: sounding through), 18.2% are a whole note up to under two
   (his standing choice), 39.9% are two whole notes or longer (asked afresh unless another
   given melody sounds through). Two whole notes is also the longest rest any generated chant
   has (12.12).

THE ONE WEAK PLACE, measured: the Audit. Its commissioned chant is the only given melody, so no
other melody ever sounds through its rests; each piece opens the dialog 5 times, a 32-piece
Audit 160 times. And as the design stands the answer changes nothing there: all 213
commissioned chants are in chant note lengths (12.8, 12.9), the limit is a crotchet on both
sides of every rest, and by C165 a passage in chant note lengths "proceeds as it does now".

Put to him: where every given melody of the passage is in chant note lengths, (1) the dialog
does not open at all and the agent proceeds as it does now, so an Audit never stops for it
(recommended), or (2) the dialog opens there too.

### 12.17 Ruled: no dialog where every given melody is in chant note lengths; the rest rules as they stand (2026-12-03; C165 tenth amendment)

HIS WORD: "1." The dialog belongs to the new route only; an Audit on a commissioned chant never
opens it.

THE REST RULES AS THEY STAND (C165 seventh to tenth amendments), for the scouting pass:

1. Every given melody of the passage in chant note lengths: nothing is asked; as today.
2. Otherwise, a rest shorter than a whole note's equivalent (four times the resting melody's
   limit): the melody sounds through; the program decides.
3. A rest of a whole note's equivalent or longer: the dialog opens at that rest in the Notation
   window; the user chooses, sounding through or having left, and may choose not to be asked
   each time.
4. That choice is then applied without a notice at every such rest shorter than two measures
   (eight times the resting melody's limit).
5. At a rest of two measures or longer the choice stops holding and the dialog opens again,
   unless another given melody sounds through that rest; then the choice holds on.
6. Neither the end of a piece nor a new run ends the choice.

The session's reading of "sounds through" in point 5, not put to him: the other given melody is
counted as sounding at every moment of the rest under points 2 to 4 themselves.

STILL OPEN: what the generated voices take in a stretch where no given melody sounds (put to
him next); the joins where the limit changes; the dialog's form (the pane beside the score of
the Audit's stop, or a window of its own); a run with no user at the screen; his word on the
session's readings (the limit never above a crotchet; a too-short stretch keeps the limit of
the stretch before it); which passages to try the route on.

Put to him: in a stretch where no given melody sounds, the generated voices (1) keep the limit
of the stretch before, their note lengths unchanged until a given melody enters again, and
before the first given melody enters take the limit of the first stretch to come
(recommended: when a voice of Palestrina's rests the others go on in the same note values, and
a change of limit there would be a change of pace with no cause in the given music), or
(2) return to the usual lengths, the limit a crotchet, whatever came before.

### 12.18 Ruled "1", and "get us to an audit point ASAP": the scouting pass BUILT (2026-12-03; C165 eleventh amendment)

HIS WORDS: "1. and get us to an audit point ASAP", and an hour later "I'm running out of time
get me to an audit asap!". "No code." ended there. What follows was built the same morning.

WHAT WAS BUILT

- `Services/Composing/PassageScout.cs` (new): the scouting pass (`PassageScout.Scout`: ordinary
  note, limit, chant note lengths, the rest rules of 12.17 with a hook that asks, the stretches
  and their limits with the least count), the melody as the search hears it
  (`PassageScout.HeardOnTheBeat`) and the passage's time against the search's time
  (`PassageTimeMap`).
- `ByLengthPitchTogetherWriting.Deploy`: the melody as given is scouted first. Where every given
  melody is in chant note lengths and the limit is a crotchet, the code path of before runs,
  untouched. Otherwise THE NEW ROUTE: the melody is heard through the time map (in a stretch
  whose limit is a quaver, at twice its lengths), on the search's beat; the finished piece, a
  dead end's incomplete piece, the structure tree and the dead-end marker are carried back
  through the same map (`OnThePage`), and where the melody sounds its own notes stand again,
  every one as given (before, the page showed repeated notes joined).
- `LeastGivenNotesOfAStretch` (12, 16 or 24; 16 as the program starts; not saved) and the
  TEMPORARY drop-down list "Least given notes of a stretch" in the Counterpoint Agent Studio
  window, to the right of "Writing technique", with its help card.
- `AskAboutRest` and the dialog (main window): the rest's place, the two choices "The melody
  sounds through this rest" / "The melody has left at this rest", and the checkbox "Ask me at
  each such rest", ticked at first (`MessageBoxLite.ShowChoicesWithCheck`, new).
- The Audit no longer puts the question about notes shorter than a quaver where the Writing
  technique is By length pitch together: the agent scouts the melody as it stands.
- Tests: `PassageScoutTests` (12). Test program: SilentFrameProbe's app path takes a given
  melody (SILENT_FRAME_GIVEN: a store melody's name or a text file), SILENT_FRAME_SUBJECT_SOURCE,
  SILENT_FRAME_SCOUTING=off, SILENT_FRAME_LEAST_NOTES, SILENT_FRAME_REST, SILENT_FRAME_SAVE_INCOMPLETE;
  `MelodyNoteLengthStyleProbe.ExportVoicesAsGivenMelodies` writes voices of Palestrina's as
  melody files.

THE SESSION'S CHOICES, NAMED (his to change)

1. A melody note that falls between the beats of the stretch's limit is NOT HEARD by the
   search: a note is heard from the first beat at which it sounds to the beat at or after its
   end; a note that begins and ends between two beats is not heard at all. Every note still
   sounds in the piece. The generated voices hold through the notes not heard; nothing judges
   those notes against them. This is how "generated voices lengthened only as needed" stands
   for now.
2. The new route is in force as the program stands, with no switch in the app (the test
   program has one). It changes only melodies that are not in chant note lengths with a
   crotchet as their limit; those were read before with their shortest note as a crotchet, the
   whole melody lengthened.
3. With no one to ask (the test programs), a melody sounds through every rest.
4. In an Audit the dialog names the rest by the melody's own bar and beat; the Notation window
   is not opened at the rest, because in an Audit the melody stands on no score.
5. A stretch's start is moved to the nearest beat of the stretch before it.
6. The readings stated earlier and not ruled stand as built: the limit never above a
   crotchet; a too-short stretch keeps the limit of the stretch before it; the list's place.

MEASURED

| What | Result |
|---|---|
| Commissioned chants, 8 modes, 2 seeds each, the scouting pass off and on | 16 of 16 written both ways, note for note the same |
| His stored melodies sounding ("Hypodorian 1 -2", "Friday the 13th, #1", "W4HIW"), 8 seeds each | 0 of 24 written (dead ends; the refusals are of the chant's notes struck under held notes, as with sounding chants on 2026-12-01). The scouting itself: the first two a quaver limit, "W4HIW" a crotchet limit on the new route |
| Eight Dorian tenor voices of Palestrina's sounding, as they stand and at half their lengths, 4 seeds each | 57 of 64 written, most in about a second |
| One tenor at half its lengths (as before) and at a quarter (limit a quaver), seed 1 | the generated voices of the second are those of the first at half the lengths, note for note (55 notes) |
| "Three sections" (33 notes in crotchets and longer; a rest; 14 notes mostly quavers; a rest; 19 notes mostly quavers), the melody counted as leaving at both rests, 8 seeds | least 12: 0 written; least 16: 2; least 24: 4 |

LISTENING FOLDER: `E:\ZylaphonX\ZyComps\Scouted melodies 2026-12-03` (five pieces and
Guide.txt): a melody in crotchets; the same melody in quavers; a melody with two runs of
quavers; the three sections at least 16 and at least 24. None at 12.

NOT BUILT, NOT DONE

- The agent over a span of a score with this technique (so several given melodies together,
  the overlap rule of the fifth amendment and the ninth's exception run only in the tests).
- The Notation window opened at the rest.
- The Amanuensis's stops and continuation on the new route: not tried (as under C164).
- Why least 12 finishes no piece of the three sections: not looked into.
- The list and the dialog were not tried on screen by the session. The whole suite was not
  run; the 38 tests of this area pass. Nothing committed.

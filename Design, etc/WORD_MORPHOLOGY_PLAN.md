# WORD MORPHOLOGY PLAN — constructing each word by parameter and probability

Drafted 2026-09-06 on his instruction, the same day as D288 ("build a plan for
how we will create a morphology for each of our words that can be used to
generate appropriate words"). Amended the same day at his direction: the
accumulated scholarship-derived DESCRIPTIONS of word function and form — the
Analysis_for_Implementation_docs, the grammar documents, and the registries
that already encode them — supply the FORM of each word kind; the corpus
supplies only the NUMBERS. Context: D288 retired verbatim corpus supply
(centonization fragments, the corpus word query). The corpus remains licit for
ANALYSIS, so the probability distributions are measured from it as aggregate
statistics and words are GENERATED from parameters and probabilities. The
existing morphology machinery (`MelodicMorphologyProfile`, ten dimensions)
describes phrase/unit structure, not words — this plan adds the word level.

**Status: APPROVED AND BEGUN 2026-09-06 — his "take your recommendations. Go
ahead and proceed." The settled decisions are recorded as D294: 1b = per
`MelodicSegmentKind` × mode; 4b = skeleton-first; 2b/3b answered through
Phase 0 per the amendment. Still open: 5b (authored-cell selection) and 6b
(phrase-dimension threading). Program tracked as ISS-226; Phase 0 in
progress.**

**Vocabulary (D296, 2026-09-07, his proposal):** a **morpheme** is the
corpus's text-word note group — a note group bounded by the Volpiano
word-boundary marks (a dash run of three or more) of the source chant's text
underlay. **Word** is reserved for the studio's `MelodicSegmentKind` unit,
which is typically assembled from one or more morphemes. Earlier documents
and records say "corpus word" for the same thing; they are not rewritten.
And per D297 (same day): the word kind briefly named Opening is named
**Initium** again — one word kind carries exactly one name. Where an earlier
document (WORD_MORPHOLOGY_FORMS.md included) says the kind Opening, read
Initium.

## The two sources, and which supplies what

- **The descriptions supply the form.** Per word kind: what the word does,
  where it starts, where it lands, what shape it takes, what it is obliged to
  accomplish. Sources in text: PsalmToneInitiumReference (initium formulas per
  psalm tone); MelodicArchitectureAndModalLogic, the Gregorian Simulation
  Master Specification Parts 1–2, and gregorian_chant_computational_framework
  (per-function descriptions of intonation, recitation, mediation,
  termination); GregorianChant_Obligations (the obligation vocabulary);
  PhraseComponentsPart2, ArsisThesis_DimensionalDials, More_on_Chant_Simulation
  and the DCSE documents (phrase-component and word-level behavior); Grammar.md
  and ZylafaunMelodicGrammar_Final.md; "Modes other Properties.txt". Sources
  already encoded as data: the per-mode ductus catalogue (each mode's opening,
  mediation, and termination entries); the phrase-type registries
  (PhraseTypeRegistry, PhrasePitchProfileRegistry, GenrePhraseConfiguration)
  with entry windows, behavior, and exit constraints; the walker's per-category
  mechanics and note ranges; the obligation scorer; his authored
  cadence-formula libraries.
- **The corpus supplies the numbers.** Probability distributions over the
  parameters the descriptions name — measured as aggregate statistics under
  D288's analysis-only rule, by the existing D232/D248 measurement machinery.
- **The standing gap this plan closes (ISS-044).** The described phrase
  semantics — entry, behavior, exit — are mostly NOT consumed in realization:
  `InitialNoteHeuristic.PickInitium`, built to filter openings through a
  phrase type's entry window, is dead code with only test callers. Phase 3
  revives the described-but-unconsumed semantics rather than inventing new
  obligations beside them.

## What already exists to build on

- The D248 measurement pipeline (`Stochastic/CorpusDefaults/`) already measures
  per-category SPAN statistics — the measurable four categories (Opening,
  Sustained, Body, Terminal) per mode with thin-mode fallback:
  `MeasuredSpanCategory` carries note-count low/median/high, median start and
  end degree, mean net change, and the up-minus-down share. This is the embryo
  of the word profile.
- The D232 corpus segmentation (`Structure/Morphology/CorpusMeasurement/`):
  syllable tokenizer, phrase segmenter, span classifier — the machinery that
  cuts corpus melodies into words and spans.
- The corpus functional index (`CantusFunctionalKind`: incipit, mediation,
  termination, ductus entries) — the corpus's own word-function vocabulary.
- The walker (`StochasticWordGenerator` + `WalkerParameters`): the
  parameter-and-probability word generator that will consume the profiles. Its
  defaults are already corpus-shaped (D248); what it lacks is a per-word-kind
  SHAPE contract.
- The report-then-review gate pattern (D232, D248): measurements land in a
  rendered report; no default changes until he has read it.

## Phases (each gated; every number a knob per his 2026-08-13 order)

0. **DIGEST THE DESCRIPTIONS.** Assemble, per word kind, the form
   specification the accumulated documentation and registries already state:
   function, entry (where the word may start), behavior (what it does inside),
   exit (where it must land), shape, obligations — each item citing its source
   document or registry. Render `Design, etc/WORD_MORPHOLOGY_FORMS.md`, one
   section per word kind. This document PROPOSES the dimension set and anchors
   (questions 2b and 3b answer themselves from the described practice; his cut
   is still final). GATE: his review — corrections to the digest are
   corrections to the profile's shape before any measurement runs.
1. **MEASURE.** Classify every measurable corpus morpheme by kind and mode using
   the D232 segmentation and the functional index; measure the dimensions the
   Phase-0 digest names (as cut by him) per kind × mode scope, with the D248
   fallback rule (per-mode where modes genuinely differ, global elsewhere,
   thin scopes fall back). Render `Design, etc/WORD_MORPHOLOGY_ROWS.md`: one
   row per kind × scope, sample sizes stated, every [DESIGNER] choice named.
   Where a measured number contradicts a described form, the row says so —
   the conflict is HIS to rule, never silently resolved either way.
   GATE: his review of the report.
2. **THE PROFILE RECORD.** The `WordMorphologyProfile` data model — shaped by
   his answers to 1b/2b/3b below, in the WalkerParameters pattern: a library of
   measured rows keyed by kind (and mode scope), sparse per-node overrides on
   the suite tree, full recipe capture, seed-stable rehydration.
   GATE: his data-model answers precede any code.
3. **GENERATE.** Wire the profile into word realization by the mechanism he
   picks at 4b. Whatever the mechanism, the contract is: a word's kind and
   profile decide its shape distributionally; the walker's grammar remains the
   note-to-note law; authored cells and the canonical cadence descent keep
   their standing unless his 5b answer changes it. This phase also REVIVES the
   described-but-unconsumed phrase semantics (the ISS-044 gap): entry windows,
   behavior constraints, and exit constraints from the phrase-type registries
   become consumed obligations, and `InitialNoteHeuristic.PickInitium`-class
   dead code is either wired or retired — not left ambiguous.
4. **CALIBRATE AND VALIDATE.** Iterative fit of generation knobs to the
   measured targets (the D279 ornament-calibration pattern), then a validation
   report (`WORD_MORPHOLOGY_VALIDATION.md`, the WALKER_CORPUS_VALIDATION
   pattern) comparing generated per-kind statistics to the corpus rows.
   GATE: his reading of the validation report.
5. **SURFACE.** Editor rows for the profile knobs (the Walker-tab descriptor
   pattern or a tab of their own — his call at build time), tooltips/tip cards
   in the operating style, help topic + ElementExplanations in the same
   commits, audition rows.

## OPEN design decisions — his (answer by number)

1b. **Granularity of the profile key.** (i) per studio word kind
    (`MelodicSegmentKind`: Initium, Tenor, Preparatio, Termination, Body, …)
    × mode, thin scopes falling back — matches the generator's vocabulary, but
    classifying corpus morphemes INTO it is inferred [recommended]; (ii) per the
    corpus's own functional kinds, with an explicit mapping table onto studio
    kinds — measures only what the corpus attests, adds a mapping layer;
    (iii) the measurable four categories only — robust, blunt.
2b. **The dimension set.** LARGELY ANSWERED BY PHASE 0 (his amendment of
    2026-09-06): the dimensions come from what the descriptions name per word
    kind, and the Phase-0 digest proposes the list with citations; his cut at
    that review is final. The candidate list drafted before the amendment is
    kept for reference: note-count distribution; contour class (level, ascent,
    descent, arch, trough, oscillation); start degree; end degree; ambitus;
    interval-class shares; repeated-note (repercussion) share; peak position;
    seam interval to the next word. Still his at the Phase-0 review: which
    dimensions are FIRST-CLASS (generation obeys them) versus REPORTED-ONLY.
3b. **The anchor.** LARGELY ANSWERED BY PHASE 0: the described practice
    anchors each word kind functionally (the initium leads to the reciting
    tone; recitation holds it; cadential words descend to their landing), so
    the profile measures relative to the word's functional anchor — the tenor
    for recitation words, the landing tone for cadential words, the final
    elsewhere. The ISS-225 defect was precisely register relative to
    function. His Phase-0 review confirms or corrects the per-kind anchors.
4b. **Generation mechanism.** (i) SKELETON-FIRST: draw the word's skeleton
    from the profile (length, contour class, landmark degrees), then the
    walker realizes it under its grammar — profile leads, walker fills
    [recommended]; (ii) GENERATE-AND-TEST: the walker produces candidates and
    the profile scores or rejects — simpler, but wasteful and can starve on
    tight profiles; (iii) RE-PARAMETERIZE ONLY: map profile values onto the
    existing WalkerParameters per kind — cheapest, cannot express landmarks
    (a start register, a peak position) as obligations.
5b. **Cadence words.** They draw his authored cells today. Does word
    morphology also govern cell SELECTION (prefer the authored cell matching
    the drawn skeleton), or are cell words left entirely to the existing
    machinery?
6b. **Relation to the phrase-level morphology.** Keep the word library
    separate, with the phrase level constraining only the SEQUENCE of word
    kinds (as today) — or thread phrase dimensions into word-profile choice?
    Deferrable; if deferred it is filed as a Low-priority issue per his
    standing rule.

## PHASE 2 — the profile record, questions put to him (one per turn)

**P2-1 (put 2026-10-29): how a first-class field holds its numbers.** The
fields that are kinds of thing (contour class, apex third, interval class,
register band) are shares by nature. The question is about the counted
fields: note count, entry, exit, ambitus. Alternatives: (a) the measured
table itself, each value with its share; (b) three numbers, low / typical /
high (the existing `MeasuredSpanCategory` pattern); (c) the table stored,
with three knobs drawn from it that stretch or shift the table when moved.
MEASURED first (throwaway awk probe over the entry and exit histograms of
`WORD_MORPHOLOGY_ROWS.md`, rows of 30 units or more, the three numbers read
as P10 / median / P90 and drawn as a triangle): of 94 histograms, a
three-number draw misplaces 23 % of the notes on average, 42 misplace a
quarter or more, worst 64 % (Initium, mode 0 annex entry); 44 have two
separate peaks, e.g. the mode 1 Initium starts on the final or a fifth above
it, rarely between — three numbers fill the gap the corpus leaves empty.
Fixed landings (every Termination and InternalTermination exit, the
Mediatio exits in modes 1, 7 and 8) fit exactly either way. Recommended:
(c). ANSWERED 2026-10-29, "Take your recommendation (c)" — D294
seventy-first amendment.

**P2-2 (put 2026-10-29): are the counted fields drawn each on its own, or
together?** Alternatives: (a) each field drawn from its own table,
independently — simplest, one table per field; (b) a chain: the note count
first, then the ambitus from a table kept for that length band (thin bands
falling back to the row's pooled ambitus table) — more tables, each
thinner; (c) independent tables plus a feasibility rule that redraws a
combination the walker cannot realize — cheap, but it removes only the
impossible, not the improbable. MEASURED first (throwaway probe
`Tests/Zylafaun.Tests/ZzJointProbe.cs`, deleted after the run; modes 1–8
pooled, kinds of 30 units or more; note count banded 1, 2, 3, 4–5, 6–8,
9–12, 13–20, 21+; ambitus capped at 7; the distance between the corpus's
joint table and the product of its two single tables, against a shuffled
floor): note count with ambitus 0.20–0.50 against a floor of 0.03–0.20 —
dependent in every kind, most in Body (0.41 vs 0.03) and the interior
Termination (0.50 vs 0.08). Concretely, for the Initium: words of three
notes or fewer spanning a fifth or more are 1.3 % of the corpus but 8.8 %
of independent draws; words of nine notes or more within a step are none
of the corpus but 5.2 % of independent draws. Entry with exit is weaker:
dependent in Body (0.26 vs 0.04), near the floor for Initium and Mediatio,
nil where the exit is fixed. Recommended: (b) for note count then
ambitus; entry and exit left independent unless he wants Body chained too.

*His question, 2026-10-29: "what are the implications of the tables being
thinner?"* MEASURED (throwaway probe `ZzThinProbe.cs`, deleted after the
run; the 40 landable rows, global and per mode, of 30 words or more):
(1) FALLBACK GROWS — with eight length bands only 75 of 251 occupied
band cells reach the 30-word floor; with three bands (1–3 notes, 4–8,
9 or more) 56 of 112 do. (2) MODE COLOUR THINS — the per-mode rows lose
most: the mode 2 Initium (42 words) has no band at the floor even with
three bands; Body keeps two of three bands in every mode but mode 6.
(3) NOISE — a range table of k words drawn from the Body 4–8-note pool
(2,113 words) misplaces, against the full pool: k = 10, 22 %; 20, 17 %;
30, 13 %; 60, 9.5 %; 100, 7.6 %; 200, 5 %. A table at the floor is
thus about 13 % off, against the 20–50 % (less a 3–20 % floor) of
drawing length and range independently. (4) A thin band must borrow —
from the same mode's pooled range table (keeps the mode, loses the
length link for that band) or from the global row's same band (keeps
the length link, loses the mode's colour for that band). (5) The knobs
stay three per field: the range knobs move every band of a row together.
Re-put as (b) with THREE length bands, a thin band borrowing the global
row's same band.

*His reply, 2026-10-29: "I'm not yet comfortable with the degradation of
modal identity implied in that. Talk to me about it."* MEASURED (throwaway
probe `ZzModeProbe.cs`, deleted after the run; a mode's table against the
all-modes table, observed distance against the mean distance of a random
draw of the same size, "beyond" = more than 1.5 × chance): (1) WHERE A
WORD'S MODE SHOWS — in its entry and exit: 43 of 64 mode rows beyond
chance, Body entries 3 to 10 × chance. The chain does not touch these
fields; they stay per mode. (2) RANGE AT A GIVEN LENGTH, Body (two thirds
of all words): near chance in most modes (exceptions: short words in
modes 2 and 5, middle words in modes 3 and 6) — borrowing costs little
there. (3) RANGE AT A GIVEN LENGTH, the framing words (Initium,
Termination, interior Termination, Mediatio): often beyond chance, the
mode 3 long Initium most (0.53 against 0.13) — borrowing the all-modes
band would wash this out, and these are the thin rows. In all, 29 of 65
range cells beyond chance. (4) THE COMPANION MODE (the same final, 1 with
2 and so on) is NOT a closer source for range: closer than all other
modes together in only 13 of 52 cells (mean distance 0.23 against 0.17;
the companion's smaller sample inflates its distance somewhat). (5) Today's
rule already borrows the all-modes row for EVERY field of a thin mode; the
chain adds borrowing for the range field only. Remedies named for him:
BLEND (a thin band keeps its own words, topped up from the wider pool the
more the fewer it has — no cliff at the floor) or BEND (each mode keeps
its own range table over all lengths, shifted per length band by the
all-modes relation — keeps the mode's shape, assumes length acts alike in
every mode). Offered: measure which keeps the modes' range better on
held-out corpus words before he chooses.

*His "yes." — HELD-OUT TEST, 2026-10-29* (throwaway probe
`ZzHeldOutProbe.cs`, deleted after the run): the modes 1–8 chants dealt
into five folds by chant id; for every (kind, mode, length band) each
method's range table is built from four folds and scored on the fifth's
words; two scores, mean log-loss over held-out words (smoothed 1 %
uniform) and the share misplaced against the held-out cell (cells of 5+
words; this share carries the held-out cell's own sampling noise, so only
differences between methods are meaningful). Methods: TODAY (the mode's
own table, length ignored, the all-modes row when the mode is thin);
BORROW (the mode's band if 30 words, else the all-modes band); BLEND
(own band plus k words' worth of the all-modes band, k = 10, 30, 60);
BEND (the mode's own table shifted by the all-modes length relation);
BLEND ONTO BEND. Share misplaced, by group:

| group | today | borrow | blend k=30 | bend |
|---|---:|---:|---:|---:|
| framing, thin cells (909 words) | 44.5 % | 31.0 % | 27.8 % (k=10: 26.8 %) | 37.9 % |
| framing, full cells (1,010) | 37.3 % | 22.2 % | 22.0 % | 33.2 % |
| Body, thin cells (127) | 57.0 % | 27.5 % | 27.5 % | 33.9 % |
| Body, full cells (5,338) | 29.3 % | 9.4 % | 9.2 % | 16.4 % |
| other kinds, thin (265) | 43.4 % | 35.4 % | 35.1 % | 42.4 % |

Log-loss orders the methods the same way. Findings: (1) ignoring length
(today) is the worst in every group — it loses more of each mode's own
range than borrowing does; (2) BLEND is best or tied everywhere and best
where his concern lies, the thin framing cells; k = 10 to 60 differ
little; (3) BEND, as built (a plain shift), loses to both — length changes
a table's spread, not only its centre; a subtler bend is untested.
Re-put: (b) the chain, three length bands, a thin band BLENDED with the
all-modes band at a strength of 30 words (the floor), so a band of 30
words is half its own, of 90 three quarters its own.

*His question, "Is your revised recommendation that subtler possible bend?"
— no, the blend; and "only run the test if it's not a big deal."* Run the
same day, same folds and scores, adding the SUBTLER BEND (each value of
the mode's own table sits in a percentile slice of the all-modes table
over all lengths; that slice is carried to the same percentiles of the
all-modes band table, so spread moves as well as centre) and BLEND ONTO
THE SUBTLER BEND (k = 30). Share misplaced:

| group | borrow | blend k=30 | plain bend | subtler bend | blend onto subtler |
|---|---:|---:|---:|---:|---:|
| framing, thin (909 words) | 31.0 % | 27.8 % | 37.9 % | 30.8 % | 28.0 % |
| framing, full (1,010) | 22.2 % | 22.0 % | 33.2 % | 24.0 % | 22.1 % |
| Body, thin (127) | 27.5 % | 27.5 % | 33.9 % | 29.9 % | 28.9 % |
| Body, full (5,338) | 9.4 % | 9.2 % | 16.4 % | 9.2 % | 9.3 % |
| other, thin (265) | 35.4 % | 35.1 % | 42.4 % | 36.6 % | 35.9 % |

Log-loss agrees. The subtler bend repairs most of the plain bend's loss
and roughly ties borrowing, but the plain BLEND stays best in the thin
framing cells and ties elsewhere; blending onto the subtler bend adds
nothing. Recommendation unchanged: the blend. ANSWERED 2026-10-29, "the
blend" — D294 seventy-second amendment.

**P2-3 (put 2026-10-29): when a knob moves, how does its table change?**
Alternatives: (a) SHIFT — the typical knob slides every value of the table
by the same amount; (b) STRETCH — each knob moves its own point (low,
typical, high) and the values between are spread or squeezed to follow;
(c) RE-WEIGHT — the values stay where they are (the same note counts, the
same start notes) and only how often each is drawn changes, so the
table's low, typical and high land on the knobs. MEASURED first (throwaway
probe `ZzKnobProbe.cs`, deleted after the run): every ordered pair of
modes with 30+ words in a kind (154 pairs per field); mode A's table
edited to mode B's low / typical / high by each rule, then compared with
B's real table (share misplaced; lower is closer):

| field | no edit | triangle from B's three numbers | shift | stretch | re-weight |
|---|---:|---:|---:|---:|---:|
| note count | 21.1 % | 23.3 % | 21.7 % | 21.3 % | 17.5 % |
| ambitus | 21.3 % | 17.3 % | 20.0 % | 24.0 % | 14.6 % |
| entry | 32.4 % | 20.8 % | 29.2 % | 27.9 % | 23.5 % |
| all three | 24.9 % | 20.5 % | 23.6 % | 24.4 % | 18.5 % |

Share of the edited table's draws on values mode A never had: shift
3.5–5.0 %, stretch 2.7–5.6 %, re-weight 0.0–0.1 % (by construction; a
knob set where the table has no value puts that region's weight on the
knob's own value). Findings: no rule turns one mode into another — the
modes differ in shape, not in centre and spread, so the knobs nudge and a
change of character means editing the table; of the three rules,
RE-WEIGHT comes closest and never invents a value (for entry, a start
note) the mode never uses. Recommended: (c). ANSWERED 2026-10-29, "c it
is then" — D294 seventy-third amendment.

**P2-4 (put 2026-10-29): how is the contour class (with its apex third)
drawn against the word's length and range?** Alternatives: (a) on its own,
with a redraw whenever it contradicts the drawn range; (b) the chain
extended — length, then range, then the contour from a table kept per
RANGE GROUP (a step or less / two or three steps / four or more), thin
groups blended as ruled for the range; (c) contour first, then length and
range drawn for that contour — the shape leads, but it reverses the
seventy-second amendment's order and splits the tables six ways.
MEASURED first (throwaway probe `ZzContourProbe.cs`, deleted after the
run; modes 1–8 pooled; the measurement's own contour rule): the contour
is tied to the range by its definition — a word within a step is Level,
100 % of the 3,099 such words; words of two or three steps are Ascent
31 %, Descent 48 %, Arch 14 %, Trough 4 %, Oscillation 2 %; words of four
steps or more Ascent 28 %, Descent 30 %, Arch 32 %, Trough 10 %. Drawn
independently of the range, the contour CONTRADICTS the drawn length and
range in 46.2 % of words (Body 50.0 %, Termination 48.3 %, Initium
22.4 %); drawn from the range group's table, in 0.7 %. Contour with the
length band is dependent too (0.23–0.34 against floors of 0.01–0.05),
but less than with the range (0.26–0.50). Recommended: (b). ANSWERED
2026-10-29, "b." — D294 seventy-fourth amendment.

**P2-5 (put 2026-10-29): how are ENTRY and EXIT drawn against the drawn
length, range and contour?** (The seventy-second amendment left them
independent, named for him to overturn.) Alternatives: (a) as ruled,
independent, no check; (b) SHAPE FIRST — length, range, contour as ruled,
then entry and exit from the mode's own entry and exit tables with the
pairs that clash with the drawn shape removed and the rest kept in
proportion; (c) ENDS FIRST — entry and exit from the mode's tables as
they are, then the length–range–contour chain with the shapes that clash
with them removed. (A fourth, the mode's own entry–exit PAIRS kept
together, measured no better than (b) and thinner; not put.) Clash: the
gap between entry and exit larger than the range; an Ascent not ending
above its start, a Descent not below; an Arch or Trough without room for
its rise against both ends; an Oscillation not ending on its start.
MEASURED first (throwaway probes `ZzEntryExitProbe.cs`, `ZzOrderProbe.cs`,
deleted after the run; modes 1–8; held out by chant, five folds):
(1) independent entry and exit clash with the word's real length, range
and contour in 49.4 % of framing-word draws, 68.0 % of Body, 46.9 % of
the rest; (2) given the word's real shape, the real (entry, exit) pair
is one draw in 48.5 for Body under (a), one in 14.1 under (b) (pairs
kept together: one in 15.5); framing words one in 10.4 against one in
4.6; (3) whole unseen words (shape and ends together), mean log-loss,
shape first against ends first: Body 5.404 against 5.561, framing 4.460
against 4.465, other kinds 6.242 against 6.356 — shape first better or
level; (4) MODE IDENTITY of start and end notes — a mode's held-out
entry and exit tables against what the draws come to: the mode's tables
drawn as they are (what (c) keeps exactly) misplace framing 18.8 %, Body
10.4 %; after the clash removal of (b) framing 17.7 %, Body 14.2 % — (b)
keeps every start and end note inside the mode's tables but bends Body's
mix a few points, which the calibration phase (Phase 4) can fit back.
Recommended: (b), the Body bend handed to Phase 4.

His question the same evening, before answering P2-5: "do we plot the
phrase shape first?" Answered from the record: NO — the phrase level
decides only the order of word kinds (plan question 6b parked, decided
for cadences only by the twenty-seventh amendment's approach region); the
joins between words are reported-only, left to the walker (fifty-first
amendment); the older phrase-type contour and arsis/thesis breath sit
behind `PhraseContourSwitch`, off by default. MEASURED then (throwaway
probe `ZzSeamProbe.cs`, deleted after the run; 6,759 pairs of adjoining
words, modes 1–8, held out by chant, five folds): the corpus starts a
word within a step of the previous word's last note in 73.6 % of pairs
(Body 72.7 %, framing 76.9 %); an entry drawn from the mode's entry table
alone does so in 45.5 % (Body 44.4 %, framing 49.7 %) — leaps of a third
or more at the joins 54.5 % against the corpus's 26.4 %; the mode's table
weighted by the corpus's join table (entry minus the previous exit, per
kind) does so in 78.0 %; the average chance given to the real entry is
15.2 % from the mode's table, 17.2 % from the join alone, 20.2 % from
both. So all three P2-5 alternatives, as put, ignore where the previous
word stopped; P2-5 is to be put again with that included.

PHRASE FIRST MEASURED at his word "3B measure it" (throwaway probe
`ZzPhraseProbe.cs`, deleted after the run; modes 1–8, held out by chant,
five folds, ten draws per phrase). Each real word keeps its own shape and
is moved up or down; only WHERE it sits is generated, by (a) the mode's
entry and exit tables given the word's shape, (b) WORD TO WORD — (a)
weighted by the corpus's join from the previous word's last note, (c)
PHRASE FIRST — an outline (start, peak, peak position, end; straight
lines between) drawn first from the mode's outlines for that phrase
length, (a) weighted by each word's distance from the outline at its
start and its end, (d) both. Phrases as the corpus measurement cuts them
(any cadence pattern after six notes) are a median of 2 words and 10
notes — too short for an outline to differ from its words (knowing the
real outline there gives a word's real placement a 44 % chance, mostly
because a two-word outline gives the words away); the comparison is
therefore run on phrases ENDING AT THE CADENCE WORDS (Mediatio, internal
termination, termination): 1,539 phrases, a median of 4 words and 16
notes. Results (share of phrases, or of start and end notes, that would
have to move to match the real ones; per mode, weighted):

| | (a) mode tables | (b) word to word | (c) phrase first | (d) both | corpus / noise |
|---|---:|---:|---:|---:|---:|
| joins within a step | 52.6 % | 72.4 % | 60.5 % | 71.7 % | 73.6 % |
| phrase peak | 13.7 % | 12.0 % | 12.7 % | 13.5 % | noise 5.8 % |
| phrase range | 11.3 % | 7.7 % | 8.2 % | 8.9 % | noise 6.4 % |
| phrase's last note | 6.5 % | 8.7 % | 5.0 % | 5.9 % | noise 3.3 % |
| Body and other words, start notes | 7.7 % | 13.2 % | 9.8 % | 14.2 % | |
| Body and other words, end notes | 8.0 % | 5.8 % | 8.8 % | 8.3 % | |
| framing words, start / end notes | 3.8 / 6.8 % | 4.7 / 8.3 % | 6.4 / 8.1 % | 6.7 / 8.4 % | |

With the real previous note and the real outline KNOWN, a word's real
placement gets a 23.5 % chance from (a), 27.2 % from (b), 28.2 % from (c),
30.4 % from (d) — the whole phrase's real outline tells about as much as
the previous word's last note, before the outline's own drawing is paid
for. A HALF-STRENGTH join (the join's weight square-rooted) was tried
against (b)'s bend of the Body start notes: the bend stayed (13.0 %) and
the joins loosened (64.3 %). Reading: phrase first gains only on the
phrase's last note, which the closing-figure cells and the cadence
approach region (twenty-seventh amendment) already place; word to word
alone keeps the joins at the corpus's level; no method reproduces the
phrase peaks (12–14 % against 6 % noise) — what governs the peak is not
found by either. Limitations: real word shapes, only their placement
generated; a three-point outline only; phrases taken as ending at cadence
words, not at the text's sense units.

**P2-5 PUT AGAIN (2026-10-29), the join and the phrase included: where
does a word sit — how are its start and end notes placed, given its
drawn shape?** (a) from the mode's entry and exit tables, the pairs that
clash with the shape removed (the first P2-5's (b)); (b) WORD TO WORD —
(a), weighted by the corpus's join from the previous word's last note;
(c) PHRASE FIRST — a phrase outline drawn first, (a) weighted by each
word's distance from it; (d) both. Recommended: (b) — the only one that
keeps the joins at the corpus's level; its cost, named: the Body start
notes' mix moves from the mode's (13 % of start notes against 8 % with
the tables alone), not cured by a weaker join; the calibration phase
(Phase 4) the untested remedy.

THE PHRASE PEAK MEASURED at his "None of the four gets the phrase peaks
right. What decides the peak is still unknown. Discuss." (2026-10-30;
throwaway probe `ZzPeakProbe.cs`, deleted after the run; the same 1,539
phrases ending at cadence words, modes 1–8, five folds by chant, five
draws per phrase; differences as above, per mode, weighted; sampling
noise for the peak 6.0 %; (b) word to word comes to 12.4–13.1 % across
runs):

(1) What word to word already gets RIGHT: the mean peak (4.04 degrees
above the final against the corpus's 3.99), its spread (1.56 against
1.59), the share of peaks within one step of the reciting tone (68 %
against 67 %), the share of phrases in which two or more words reach the
peak (32 % against 33 %).

(2) What it gets WRONG is which degree. The real peaks favour the
reciting tone (mode 4: 44 % against 30 %; mode 6: 36 % against 14–18 %;
mode 8: 40 % against 33 %) and the octave of the final in mode 5 (23 %
against 11 %), and avoid the B degree in the modes on D, E and G (mode 3:
4 % against 15–17 %; mode 8: 7 % against 13 %; mode 1: 15 % against
20–22 %; mode 2: 6 % against 11 %). Degrees cannot tell B from B♭; in the
modes on F, where B is mostly B♭, it is not avoided (mode 5: 20 % against
15 %).

(3) Nothing about the phrase predicts its peak much better than the mode.
The average chance given to a held-out phrase's real peak: mode alone
17.9 %; with the length band 19.3 %, the number of words 18.9 %, the
place in the chant (first, middle, last, only) 17.8 %, the genre 18.1 %,
the phrase's last note 18.8 %, its first note 18.7 %, the previous
phrase's peak 17.8 %, the highest note of the chant's OTHER phrases
18.0 %, the widest word's own range 19.0 %, last note and widest word
together 19.7 %. No phrase-level and no piece-level ceiling is found.
Facts measured on the way: in multi-word phrases (mean 5.4 words) the
peak is first reached in the FIRST word 45.5 % of the time, in the last
17.5 %; the opening word (Initium) holds 17 % of the peaks while being
7 % of the words; two-thirds of these phrases reach their peak in one
word only, and 58 % of all phrases touch it with one note; longer phrases
peak higher (the shortest band 0.5 degree below the reciting tone, the
longest 1.2 above); first and middle phrases peak 0.4 degree above the
reciting tone, last phrases at it.

(4) Remedies tried on held-out chants:
- The peak drawn FIRST as a ceiling (no word may rise above it; the
  phrase redrawn, up to 200 tries, until a word reaches it): the peak
  comes to sampling noise (5–6.5 %). Drawn without regard to the cadence,
  it moves the phrase's last note (18.5 % against 8.6 %) and the framing
  words' end notes (16 % against 9 %). Drawn knowing the cadence's last
  note (that note given), a quarter of the phrases cannot reach it with
  their words, and the joins loosen to 68–69 % within a step.
- The REAL peak given as the ceiling improves everything: peak 1 %, last
  note 4.0 %, framing start and end 3.4 / 5.0 %, Body start 11.4 %, joins
  72.4 %. The words fit the right peak well; what is missing is choosing
  that peak for the words that were drawn.
- A table of where the mode's words put their HIGHEST note, multiplied in
  with the entry and exit tables: at full strength it crowds the peaks
  onto the reciting tone (77 % within one step against 67 %; spread 1.27
  against 1.59) and bends the Body start notes to 19 %; at half or a third
  strength the peak gains two points (11 % against 13 %) while the Body
  start notes bend to 16–17 % against 13 %.

Reading: the peak's HEIGHT comes right of itself; its DEGREE is a modal
property — the reciting tone (and the octave in mode 5) as the summit, the
B degree avoided as a summit — which none of the four P2-5 ways
reproduces and no remedy tried fixes without bending the start notes or
loosening the joins. The real chant places a word knowing where its
highest note will land; the design places it by the word's start and end
notes and the join. That staging is a SIMPLIFICATION, named here: summit
degrees 11–13 % off against 6 % noise under every way tried. Untested:
the calibration phase (Phase 4) holding the mode's table of summit
degrees as a target; one joint table of start note and highest note.
P2-5 stands as put; the summit cost is shared by all four ways.
Limitations: as for the phrase-first measurement; B and B♭ not told
apart.

P2-5 ANSWERED 2026-10-30, "b" — word to word — D294 seventy-fifth
amendment.

**P2-6 (put 2026-10-30, at his "run it."): the REGISTER BAND — with words
placed word to word, how is the generation held to it?** The register
band is first-class (fifty-first amendment (5)): the word's mean degree
against the final — Low at 1 or below, Mid at 3 or below, Upper above
([DESIGNER] edges). Under the seventy-fifth amendment a word's place is
drawn from its start and end notes and the join, so its band already
follows from the placement. MEASURED first (throwaway probe
`ZzRegIntProbe.cs`, deleted after the run; the same 7,725 words in 1,539
phrases ending at cadence words, modes 1–8, five folds by chant, five
draws per word; band shares per kind and mode against the real ones,
weighted; sampling noise 2.5 %):

| | band off | joins within a step (corpus 73.6 %) | Body start notes off | other start notes off |
|---|---:|---:|---:|---:|
| mode tables only (for reference) | 6.9 % | 52.4 % | 8.4 % | 7.7 % |
| word to word, ruled — the band follows | 8.1 % | 72.1 % | 13.9 % | 8.7 % |
| the band drawn first, the word placed inside it | 3.5 % | 53.2 % | 8.8 % | 15.9 % |
| the band drawn first, knowing the previous word's band | 3.1 % | 58.9 % | 8.3 % | 16.3 % |
| the band table as an extra weight on the placement | 13.6 % | 72.4 % | 17.4 % | 8.8 % |
| the same at half strength | 10.5 % | 71.9 % | 15.4 % | 8.6 % |

Under word to word the cadence words' bands come right (Termination
1.3 %, internal termination 2.1 %); the Body words drift to the middle
band (Low / Mid / Upper 39 / 47 / 14 % against the corpus's 40 / 41 /
19 %); Initium 7.0 %, Mediatio 10.3 %, InternalMelisma 12.7 % per mode.
The drift is the same Body bend as the start notes': the join keeps a
word near where the previous word stopped. Drawing the band first puts
it right and gives up the joins (53–59 %), undoing the seventy-fifth
amendment; weighting by the band table counts twice what the start and
end tables already carry, and the band gets worse. Alternatives: (a)
FOLLOWS — no band is drawn; it follows from the placement, is shown in
the report, and is held by the calibration phase (Phase 4) as a target
beside the Body start notes; (b) DRAWN FIRST, the word placed inside it;
(c) DRAWN FIRST KNOWING THE PREVIOUS WORD'S BAND; (d) a WEIGHT on the
placement. Recommended: (a). Its cost, named: the band 8 % off against
2.5 % noise until calibration, which is untested; it changes the
fifty-first amendment's (5) for the band — held through calibration, not
by a draw. ANSWERED 2026-10-30, "a" — D294 seventy-sixth amendment.

MEASURED ON THE WAY, for the next question (the interval shares, also
first-class, fifty-first amendment (6)): 6,755 words of two notes or
more, 25,232 moves. The moves by the word's range group: within a step —
unison 35 %, step 65 %; two or three steps — unison 15 %, step 68 %,
third 15 %, fourth 2 %; four or more — unison 15 %, step 63 %, third
16 %, fourth 4 %, fifth or wider 2 %; by length band the mix hardly
moves. Dependence (Cramér's V; floor by shuffling the labels across
words): on the range group 0.09–0.27 (floors 0.02–0.06), on the length
band 0.06–0.19 (Body 0.06), on the contour 0.07–0.19. Moves drawn one by
one from the kind's table contradict the word's drawn range (a move wider
than the range, or moves too narrow to span it) in 30.7 % of words (Body
35.5 %); from the range group's table in 24.3 %; range group and length
band 22.7 %. The average chance given to each real move: 38.3 % from the
kind and mode, 39.7 % with the range group, 40.3 % with range group and
length band.

**P2-7 (put 2026-10-30, at his "proceed."): the INTERVAL SHARES — how is a
word filled between its placed start and end notes, and what holds its mix
of unisons, steps, thirds, fourths and fifths?** The interval shares are
first-class (fifty-first amendment (6)). Under the seventy-fourth and
seventy-fifth amendments a word's length, range, contour with apex third,
start note and end note are all drawn before its inner notes. MEASURED
first (throwaway probe `ZzFillProbe.cs`, deleted after the run; 5,263
words of three notes or more, 23,740 moves, modes 1–8, five folds by
chant, five fills per word; each word keeps its REAL length, range,
contour, apex third, start and end notes, and only the notes between are
generated; tables from the other four folds, blended per kind at 30 as
ruled; differences per kind and mode, weighted, against the noise of a
resampled corpus):

(1) DRAWN FREELY, one move at a time from the shares: 93.7 % of the words
miss their own shape (86.1 % do not end on their end note, 71.5 % miss
their range). With the ends placed first, a free draw cannot stand.

(2) A HELD FILL looks ahead: before each note, every way of finishing the
word is weighed — ending on the placed end note, keeping the drawn range
and touching both its top and its bottom, keeping the drawn contour and
apex third — and the next note is drawn in proportion to its own weight
times the weight of all the ways of finishing from it. No word slipped
its shape; the weights decide only the inner notes. Results:

| held fill, weighted by | mix off (noise 2.3 %) | unison / step / third / fourth / fifth+ (corpus 17.2 / 66.4 / 13.4 / 2.2 / 0.8) | contrary step after a third or wider (corpus 29.4 %) | inner notes' degrees off (noise 4.5 %) | real word one draw in |
|---|---:|---|---:|---:|---:|
| nothing (every move alike) | 30.5 % | 22.3 / 37.2 / 22.7 / 11.1 / 6.7 | 21.2 % | 14.5 % | 98.6 |
| the walker's present weights and leap rules | 11.2 % | 24.1 / 57.8 / 14.2 / 2.9 / 0.9 | 37.9 % | 12.8 % | 28.6 |
| the profile's shares, no rules | 2.1 % | 17.0 / 66.4 / 13.8 / 2.1 / 0.7 | 37.7 % | 12.6 % | 26.2 |
| the shares, the walker's leap bans and turn-back bonus | 2.2 % | 17.0 / 66.4 / 13.2 / 2.6 / 0.8 | 42.5 % | 12.8 % | 24.4 |
| the shares, the walker's leap bans only | 2.3 % | 17.3 / 66.3 / 13.8 / 1.9 / 0.7 | 37.3 % | 12.8 % | 23.9 |
| the corpus's move-after-move table | 2.1 % | 17.2 / 66.0 / 13.6 / 2.4 / 0.9 | 32.2 % | 11.7 % | 23.3 |
| shares with bans and bonus × the mode's note table, half strength | 2.3 % | 17.3 / 66.0 / 13.3 / 2.6 / 0.8 | 41.8 % | 8.6 % | 22.1 |
| move-after-move × the mode's note table, half strength | 2.3 % | 17.6 / 65.3 / 13.8 / 2.4 / 0.9 | 31.4 % | 7.8 % | 21.6 |

(3) The shape alone does not give the mix (30.5 % off: too many leaps).
The walker's present weights give a repeated note the same weight as a
step in either direction, so it repeats too often (24 % against 17 %):
11 % off. The profile's shares as the weights put the mix at noise with
no fitting, in every kind group (Body 1.5 % against noise 1.4 %).

(4) TURNING BACK after a leap: holding the range already turns the line
back (37.7 % contrary steps with no rule at all, against the corpus's
29.4 %); the walker's 2.5 × bonus for the contrary step on top of that
overshoots further (42.5 %). The corpus's move-after-move table — the
next move counted per previous move (none, repeat, step up, step down,
third or more up, third or more down), per kind and mode — comes closest
(32.2 %).

(5) The walker's bans as modelled (no two leaps of a fourth or more
running; no further third in a leap's own direction; nothing wider than a
fifth) make 40 of the 5,263 real words (0.8 %) impossible, and 3 words
cannot be filled at all.

(6) MODE IDENTITY of the inner notes: every fill held only by its
intervals puts the inner notes 12–13 % off the mode's (noise 4.5 %; Body
9.5–10 % against 3.1 %). Weighting each inner note also by the mode's own
table of the degrees that kind uses, at half strength, brings this to
8.6 % (7.8 % with the move-after-move table), and the word's highest note
from 6.5 % to 4.5 % off (noise 6.9 %), with the interval mix still at
noise; at full strength it is worse (9.6 %, the mix 3.1 %). This is put
as the next question, P2-8.

Alternatives: (a) THE WALKER AS IT IS, held to the shape — its own
weights and leap rules; the shares reported and fitted in the calibration
phase (Phase 4); 11 % off until fitted; (b) THE SHARES AS THE WEIGHTS,
the walker's leap bans kept, its turn-back bonus dropped — the mix at
noise, a contrary step after a leap 37 % against 29 %; (c) THE SHARES AS
THE WEIGHTS, the walker's leap rules all kept — the mix at noise, a
contrary step 42.5 %; (d) THE CORPUS'S MOVE-AFTER-MOVE TABLE as the
weights, in place of the shares and the walker's leap rules — the mix at
noise, a contrary step 32 %, no real word impossible; a new profile field
(six previous-move cases per kind and mode, thinner, blended as ruled)
and the walker's rules no longer the note-to-note law for intervals,
which amends D294's point 3. Recommended: (b) — it holds the first-class
shares as the fifty-first amendment asks and keeps D294's division of
labour; its cost, named: turning back after a leap 8 points above the
corpus, for the calibration phase to hold.

LIMITATIONS: (1) measured on real skeletons — in generation the length,
range, contour, apex third, start and end notes are all drawn, so their
errors add, untested end to end; (2) the walker is modelled only in its
interval weights and its leap rules, one move deep — its leap debt over
several moves, bounce damping, tritone ban, fifth-only-to-a-structural-
note rule, conjunct-dominance window, repercussion runs, gravity and
register rules are not modelled; (3) a held fill CHANGES THE WALKER'S
MECHANISM under (a), (b) and (c) alike: today it walks forward with a pull
toward a target; held, it looks ahead to the word's end, and each of its
rules that remembers more than the last move (the conjunct window, the
repercussion run cap, the leap debt) adds to what the look-ahead must
carry — buildable, not yet costed; (4) the noise figures are those of a
resampled corpus — fills given the real words' own ends can fall below
them; (5) B is not told from B♭.

*His question, 2026-10-30: "I don't understand why the leap properties
can't be integrated into the walker."* They can; (d) as first put was
wrong to say it takes the note-to-note law from the walker. Built INTO
the walker, (d) is: the walker, weighing each candidate next note, takes
its interval-and-leap weight from the counted table's row for the move
just made, in place of its hand-set interval weights and turn-back bonus;
its other rules stay (tritone ban, fifth only to a structural note,
gravity, register, repercussion), and it still decides each next note —
what changes is that its leap numbers are counted from the corpus instead
of set by hand, as (b) does for the interval weights. D294's point 3
stands. MEASURED the same day (throwaway probe, deleted): the table with
the walker's bans kept on top — the mix 2.1 % off (noise 2.3 %), a
contrary step after a third or wider 32.7 % (corpus 29.4 %), another
third or wider onward 2.8 % (corpus 4.6 %), inner notes 11.6 % off (12.9 %
under (b)), the real word's inner notes one draw in 21.3, the same 40 real
words impossible: the bans cost almost nothing on top of the table.
Recommendation CHANGED to (d), built into the walker, the bans kept; its
costs, named: a larger table, thin after a leap and leaning on the
all-modes counts; too few onward leaps (2.8 % against 4.6 %). Left to
decide under (d), one at a time: what the leap sliders become (knobs that
re-weight the table's rows, as the seventy-third amendment rules for the
other tables; one strength slider; or removed); whether the leap-debt and
bounce rules, which look back more than one move, stay.

P2-7 ANSWERED 2026-10-31, "2d" — the move-after-move table built into the
walker, its bans kept on top; the sliders the table replaces become
"knobs that re-weight the table's lines" — D294 seventy-seventh
amendment. His word on the leap-debt and bounce rules: "discuss" (below).

**THE LEAP-DEBT AND BOUNCE RULES MEASURED at his "discuss" (2026-10-31;
the seventy-seventh amendment's point (6)).** The two rules, as the walker
keeps them (`WalkStepEvaluator`, `StochasticWordGenerator`): the LEAP DEBT
— after a leap of a fourth or more, no further fourth or more and no third
or more in the same direction until a contrary move pays it back; a repeat
or a step onward postpones the payment (begun from his observation of
2026-06-10, a fifth, one step back, then another fifth close by; since
D248, 2026-08-26, one contrary step pays it after a fourth or a fifth; the
intonation fifth from the final to the reciting tone is paid by two
soundings of the reciting tone); the BOUNCE — after a leap of a third or
more, a later leap of a third or more the other way landing within a step
of the note the first one left is weighted down (× 0.15 to × 0.85 by size
and direction; hand values). Throwaway probe `ZzLeapRulesProbe.cs`,
deleted after the run; the same 5,263 held-out words, each keeping its
real outline; the fill of the seventy-seventh amendment (the
move-after-move table, held to the shape) with each rule added; within
words only:

| | real | table + one-move bans (as ruled) | + leap debt | + bounce | + both | table, fifth ceiling only |
|---|---:|---:|---:|---:|---:|---:|
| after a fourth or more, broken by the next move | 5.9 % | 0 | 0 | 0 | 0 | 5.9 % |
| broken later (after a repeat or a step onward) | 5.5 % | 4.2 % | 0 | 3.8 % | 0 | 3.7 % |
| two fourths or more within two moves | 3.4 % | 2.1 % | 1.1 % | 1.6 % | 0.7 % | 5.2 % |
| a fifth, one step back, another fifth (count) | 0 in 711 leaps | 5 in 3,626 | 4 in 3,508 | 3 in 3,406 | 4 in 3,284 | 1 in 3,862 |
| a later leap back to within a step of the earlier leap's start | 62.0 % | 62.1 % | 61.8 % | 49.9 % | 50.5 % | 62.7 % |
| real words it cannot produce (of 5,263) | | 40 | 77 | 40 | 77 | 2 |
| interval mix off (noise 2.3 %) | | 2.2 % | 2.3 % | 2.7 % | 2.9 % | 2.0 % |
| contrary step after a third or wider (real 29.4 %) | | 32.8 % | 32.1 % | 34.6 % | 36.0 % | 31.5 % |

Findings: (1) the BOUNCE rule works against the real chants — they leap
back to within a step of the earlier leap's start in 62 % of such later
leaps, the table alone gives the same, and the rule cuts it to 50 % and
worsens the interval mix and the turning back; (2) the LEAP DEBT forbids
11.4 % of what the real chants do after a fourth or more (5.9 % at once,
5.5 % later) and doubles the real words the fill cannot produce (77); (3)
neither rule prevents his 2026-06-10 pattern: the real chants have none in
711 leaps, the fill with the rules 3–5 in about 3,500, with the table
alone 1 — the bans narrow the ways a word can meet its range, and the fill
concentrates on those left; (4) the two one-move bans kept by the
seventy-seventh amendment's point (3) themselves remove the 5.9 % at once
after a leap and make 40 real words impossible; without them, keeping only
the fifth as the widest move, the fill matches the real chants at once
after a leap, but places two fourths or more within two moves 5.2 % of the
time against 3.4 %. The inner notes' degrees did not move between the
variants (11.5–12.0 %, within the runs' spread).

Alternatives: (a) both rules dropped, the ruled bans kept; (b) the leap
debt kept, the bounce dropped; (c) both kept; (d) both dropped AND the two
one-move bans, the fifth kept as the widest move — this amends the
seventy-seventh amendment's point (3). Recommended: (d), the closest to
the real chants on every leap measure but one; its cost, named: two
fourths or more within two moves 5.2 % against 3.4 %. LIMITATIONS: within
words only — the walker carries an unpaid debt into the next word, and the
joins between words were not tested; real word outlines; the walker's
other rules not modelled; small counts (the real chants' 3.4 % is 24
cases in 711 leaps).

ANSWERED 2026-11-01, "4M, but we still want a dial on the ban", then, on
being told that a dial on the first ban could reach the real 3.4 % and one
on the second could only move away from the real chants: "The purpose of
such dials is to allow creative violations, it should carry that caveat."
— D294 seventy-eighth amendment: (d), the leap debt, the bounce and the two
one-move bans dropped as rules, the fifth the widest move; each one-move
ban a DIAL from no effect to forbidden, off at start, for creative
violations and saying so in its help card; the 5.2 % against 3.4 % left to
the calibration phase. The ruled fill is now column T5 of the table
above: the inner notes under it 11.5 % off the mode (noise 4.5 %). NEXT:
P2-8, re-measured under this fill before it is put.

**P2-8 — THE MODE'S NOTE TABLE ON THE INNER NOTES, RE-MEASURED under the
ruled fill (2026-11-01).** The question: is each inner note weighed also by
the mode's own table of the notes the word kind uses, on top of the
move-after-move table, and how strongly. Throwaway probe
`ZzInnerNotesProbe.cs` (rebuilt from the leap-rules probe; deleted after
the run); the same 5,263 held-out words, each keeping its real outline,
five fills each; the fill of the seventy-eighth amendment (the table,
nothing wider than a fifth, no other leap rule); each next note's weight
multiplied by its share in the kind-and-mode note table (blended with all
modes at 30 words) raised to a STRENGTH; two tables tried — every note of
the word, or the inner notes only:

| | real (noise) | none | all notes ½ | all notes full | inner ¼ | inner ½ | inner ¾ | inner full |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| inner notes' degrees, off | (4.5 %) | 11.7 % | 7.5 % | 9.4 % | 8.9 % | 7.8 % | 8.1 % | 9.2 % |
| word's highest note, off | (6.8 %) | 6.1 % | 4.5 % | 4.4 % | 4.5 % | 3.9 % | 4.4 % | 4.2 % |
| word's lowest note, off | (6.3 %) | 5.6 % | 3.9 % | 4.5 % | 4.2 % | 4.0 % | 4.1 % | 4.2 % |
| interval mix, off | (2.3 %) | 2.0 % | 2.4 % | 3.6 % | 2.2 % | 2.1 % | 2.4 % | 3.0 % |
| the framing kinds' interval mix, off | (2.7 %) | 2.4 % | 3.4 % | 5.6 % | 2.6 % | 2.7 % | 3.3 % | 4.5 % |
| inner notes on the final (any octave) | 20.8 % | 16.1 % | 19.3 % | 22.2 % | 17.3 % | 18.6 % | 19.4 % | 20.4 % |
| inner notes on the reciting tone | 13.7 % | 11.8 % | 12.1 % | 12.0 % | 11.9 % | 12.0 % | 12.0 % | 12.1 % |
| contrary step after a third or wider | 29.4 % | 32.6 % | 31.9 % | 29.4 % | 32.1 % | 32.3 % | 31.1 % | 30.6 % |
| two fourths or more within two moves | 3.4 % | 4.6 % | 5.6 % | 6.6 % | 5.6 % | 5.3 % | 6.1 % | 5.8 % |
| the real inner notes, one draw in | | 23.1 | 21.3 | 24.4 | 21.4 | 21.5 | 22.5 | 24.3 |

Findings: (1) half strength is best with either table — the inner notes
from 11.7 % to 7.5–7.8 % off (noise 4.5 %), the word's highest and lowest
notes below noise; full strength is worse on every line; (2) the
inner-notes table at half keeps the interval mix at noise in every kind
group; the all-notes table at half puts the framing kinds' mix above
noise (3.4 % against 2.7 %); (3) NO variant lifts the RECITING TONE: 11.8–
12.1 % of inner notes against the real 13.7 %, while the FINAL rises from
16.1 % to 18.6–19.3 % at half (real 20.8 %); (4) the note table adds close
fourths: two within two moves from 4.6 % to 5.3–5.6 % at half (real 3.4 %);
the run-to-run spread on that line is about half a point (the same fill
gave 5.2 % in the leap-rules run, 4.6 % here).

SIMPLIFICATION, named as a decision: the walker weighs each next note by
the PRODUCT of two separately counted tables — how the note is reached
(the move table) and where it lands (the note table) — as if the two were
independent; the real chants choose both at once. The half strength is a
hand-set allowance for what the two tables count twice, which is why full
strength is worse. A joint table (each move counted per note it lands on,
per kind and mode) would remove the product but splits every cell of the
move table by the note, far thinner; not measured.

Alternatives: (a) NO NOTE TABLE — the inner notes 11.7 % off, left to the
calibration phase; (b) THE ALL-NOTES TABLE at half strength; (c) THE
INNER-NOTES TABLE at half strength — a new profile field, the inner notes'
degrees per kind and mode, blended as ruled; the start and end notes keep
their own tables (seventy-fifth amendment), so nothing is counted twice
there; (d) either table at full strength. Recommended: (c) — within the
spread of (b) on the inner notes (7.8 % against 7.5 %), with the interval
mix at noise in every group; its costs, named: the reciting tone still 1.7
points short and the final 2.2 points short; close fourths 5.3 % against
3.4 %; the strength one half a hand value. LIMITATIONS: real word
outlines, not drawn ones; within words only; the walker's other rules not
modelled; four strengths tried, none fitted; B is not told from B♭.

P2-8 ANSWERED 2026-11-01, "3a" — (c), the inner-notes table at half
strength, a new counted field of the profile; what it leaves short (the
reciting tone 12.0 % against 13.7 %, the final 18.6 % against 20.8 %,
close fourths 5.3 % against 3.4 %) held by the calibration phase as
targets — D294 seventy-ninth amendment.

**P2-9 (put 2026-11-01): THE WALKER'S OTHER HARD RULES on top of the
tables.** The seventy-seventh amendment's point (3) kept "its other rules";
they were never measured against the real chants. Throwaway probe (the
P2-8 probe extended, deleted after the run; source kept local as
`Tests/Zylafaun.Tests/obj/ZzInnerNotesProbe.kept.txt`): each of the
walker's one-move and few-note hard rules (`WalkStepEvaluator`) checked
against the 5,263 held-out real words of three notes or more, and against
the ruled fill (the seventy-eighth and seventy-ninth amendments, "I5"):

| the rule, as the walker refuses it | real words breaking it | real moves | the ruled fill: words / moves |
|---|---:|---:|---:|
| a repeated note, except the reciting tone in a recitation word | 2,513 (47.7 %) | 16.31 % | 47.5 % / 16.65 % |
| a tritone between neighbouring notes (B read as B natural) | 5 (0.1 %) | 0.02 % | 0.7 % / 0.15 % |
| a fifth onto a note other than the final or the reciting tone | 49 (0.9 %) | 0.21 % | 1.6 % / 0.37 % |
| after a fourth or more (a fifth, or landing off the final and reciting tone), neither a contrary step nor a repeat | 198 (3.8 %) | 0.87 % | 4.1 % / 0.98 % |
| the word's last move a fourth or more onto a note other than the final or reciting tone | 77 (1.5 %) | 0.32 % | 1.6 % / 0.36 % |
| two thirds in one direction, not all three notes on the mode's triad | 80 (1.5 %) | 0.36 % | 1.0 % / 0.24 % |
| a group of 2 to 4 notes repeated at once | 428 (8.1 %) | 2.54 % | 11.4 % / 4.14 % |
| the same, repeated notes collapsed | 488 (9.3 %) | 2.90 % | 11.9 % / 4.47 % |
| a mirror figure X-Y-Z-Y-X from a turning point, not on the final | 242 (4.6 %) | 1.08 % | 4.5 % / 1.14 % |
| circling a note (the same note three times, a neighbour on each side between) | 267 (5.1 %) | 1.25 % | 4.3 % / 1.14 % |
| ANY of these | 3,020 (57.4 %) | 23.17 % | 58.0 % / 25.05 % |

Measured also, in the fill: the four rules the real chants break least
(the tritone, the fifth only onto the final or reciting tone, the last
move, the stacked thirds) kept HARD on top of the ruled fill — 163 real
words impossible (3.1 %, against 2) and 32 unfillable; fifths 0.5 % of
moves against the real 0.8 %; another third or more onward after a third
1.8 % against 4.6 %; close fourths 6.0 % against 5.0 % without them; the
inner notes 7.5 % off (7.7 % without).

Findings: (1) as they stand, the walker's hard rules refuse 57 % of the
real words; the REPEATED-NOTE ban alone refuses 48 % of them (16 % of
their moves). The generator has no later stage that adds repeated notes
to ordinary words — its repercussion layer (`RepercussionExpansion`,
`RepercussionArticulationParameters`) serves the authored and cadential
tenor cells, and the walker's repercussion dial only recitation words —
so the generator's ordinary words carry no repeated note today, and the
seventy-seventh amendment's table (17.2 % repeats) cannot be drawn while
the ban stands; (2) the ruled fill ALREADY breaks each rule at about the
real chants' rate (mirror 4.5 % against 4.6 %, circling 4.3 % against
5.1 %, the leap rule 4.1 % against 3.8 %); it over-produces three: the
tritone (0.7 % of words against 0.1 %), the fifth onto an ordinary note
(1.6 % against 0.9 %), the repeated group (11.4 % against 8.1 % — a table
one move deep cannot see a repetition); (3) keeping the four rarely broken
rules hard costs 163 real words and thins the leaps.

THE RECITING TONE, traced the same day (the shortfall the seventy-ninth
amendment leaves to calibration, 12.0 % against 13.7 %): it falls short
where the reciting tone lies INSIDE the word's range (30.8 % of those
words' inner notes in the real chants, 24.6 % in the fill) and in the
recitation (Tenor) words (72.3 % against 64.4 %, 354 real inner notes);
runs on it, 11.3 per 100 words against 9.0. The walker's SOFT reciting-tone
weights (the repercussion weight, the departure and return weights around
the tenor) were not in the probe; they are the next question after this.

Alternatives: (a) ALL KEPT HARD, as the seventy-seventh amendment's point
(3) reads — 57 % of the real words impossible, no repeated note in an
ordinary word; (b) ALL DROPPED AS HARD RULES, each a DIAL off at start for
creative violations (the seventy-eighth amendment's rule), only nothing
wider than a fifth staying hard — 2 real words impossible; the three
over-produced left to the calibration phase; (c) AS (b), BUT THE TRITONE
BAN STAYS HARD — at most 5 real words more impossible (B not told from
B♭, so the real count is uncertain); (d) THE FOUR RARELY BROKEN RULES
HARD, the rest dials — 163 real words impossible, fewer fifths and onward
thirds. Recommended: (c) — modal identity guarded where it is gravest, at
almost no cost; its costs, named: fifths onto ordinary notes 1.6 % of words
against 0.9 % and repeated groups 11.4 % against 8.1 %, left to the
calibration phase. Any of (b)–(d) amends the seventy-seventh amendment's
point (3). LIMITATIONS: the rules were checked on real words one by one;
only (d) was run inside the fill; (c) inside the fill not run (its cost
bounded by the 5 real words); not checked: the framed tritone (it needs
the line's running low note), the conjunct-dominance window (set by a
dial), the subfinal overshoot (recitation words only), the gesture-scale
mirror; the recitation word's exemptions applied only to the repeated note
and the two-note group; within words only; B is not told from B♭.

P2-9 ANSWERED 2026-11-01, "3a. As 2a, but the tritone ban stays hard" —
(c): every other hard rule of the walker a DIAL, off at start, for
creative violations; the tritone ban hard (the framed tritone read as part
of it, unmeasured — a choice named); repeated notes in ordinary words drawn
from the table as the real chants have them — D294 eightieth amendment.
NEXT: P2-10, the walker's SOFT weights on top of the tables, measured
first.

**P2-10 (put 2026-11-01): THE WALKER'S SOFT WEIGHTS on top of the
tables.** What is left of the walker's hand-set weights once the tables
replace its interval weights, turn-back bonus and bounce (seventy-seventh
and seventy-eighth amendments) and the held fill replaces its pull toward
a target: (1) in a RECITATION word, the repeat on the reciting tone
weighted × 4.02 (3 × (0.5 + 1.5 × the repercussion dial's 0.56), runs
below 3), the FORCING draw (sitting on the reciting tone, the walker
repeats it with probability 0.56, runs below 3), the departure upward
from the reciting tone (a step × 0.32, a third × 1.4, wider × 5.4) and,
above the reciting tone, return to it × 1.3, stay above × 0.15, pass
below × 1.55; (2) in OTHER words, a step up from the reciting tone × 0.5
and, above it, a move to or below it × 1.5, a descent staying above × 1.3;
(3) the mutable B STEP (modes 1, 2, 5–8) × 0.6; (4) in a recitation word
of an authentic mode, a note below the final × 0.5 per degree. Throwaway
probe `ZzSoftWeightsProbe.cs` (deleted; source kept local as
`Tests/Zylafaun.Tests/obj/ZzSoftWeightsProbe.kept.txt`); the 5,263
held-out words, 98 of them recitation (Tenor) words; the ruled fill (the
seventy-seventh to eightieth amendments, the tritone between neighbours
refused) with the weights added:

| | real (noise) | the ruled fill | + recitation weights and forcing | + recitation weights, no forcing | + B step only | + every weight | (b): recitation weights without forcing, B step |
|---|---:|---:|---:|---:|---:|---:|---:|
| inner notes' degrees, off | (4.5 %) | 7.7 % | 8.0 % | 7.8 % | 7.2 % | 7.6 % | 7.2 % |
| interval mix, off | (2.3 %) | 2.2 % | 2.3 % | 2.3 % | 2.3 % | 2.5 % | 2.5 % |
| the framing kinds' interval mix, off | (2.9 %) | 2.8 % | 2.8 % | 2.9 % | 3.1 % | 2.9 % | 3.3 % |
| recitation words: inner notes on the reciting tone | 72.3 % | 64.0 % | 64.5 % | 73.1 % | 65.4 % | 65.4 % | 72.3 % |
| recitation words: runs on it per 100 words / mean length / runs of 4+ | 118 / 2.77 / 17.3 | 98 / 2.86 / 17.3 | 97 / 3.16 / 23.7 | 121 / 2.85 / 19.8 | 100 / 2.86 / 18.4 | 98 / 3.17 / 25.1 | 123 / 2.80 / 20.4 |
| recitation words: inner notes above the reciting tone | 16.7 % | 18.9 % | 13.0 % | 13.0 % | 18.5 % | 11.4 % | 12.5 % |
| other words: inner notes on the reciting tone | 12.5 % | 11.1 % | 10.7 % | 10.8 % | 11.3 % | 10.9 % | 11.2 % |
| words with the reciting tone inside their range: on it | 30.8 % | 25.1 % | 23.8 % | 24.5 % | 26.0 % | 24.4 % | 25.8 % |
| inner notes on the mutable B step | 7.1 % | 8.6 % | 8.7 % | 8.6 % | 6.9 % | 7.0 % | 6.9 % |
| inner notes on the final | 20.8 % | 18.5 % | 18.4 % | 18.6 % | 18.9 % | 18.9 % | 18.9 % |

Findings: (1) in recitation words the walker's reciting-tone weights
WITHOUT the forcing draw bring the reciting tone to the real chants'
share (73.1 % against 72.3 %) and its runs nearly so; WITH the forcing,
the share stays at 64.5 % and runs grow too long (runs of four or more
23.7 per 100 words against 17.3); the forcing alone lowers the share
(58.5 %); (2) the B-step weight brings the mutable B step to the real
share (6.9 % against 7.1 %, from 8.6 %) and the inner notes to 7.2 % off,
at a framing-kinds interval mix just above noise (3.1–3.3 % against 2.9
%); (3) NO weight repairs the reciting tone in ordinary words (25–26 %
against 30.8 % where it lies inside the word's range), and the other
words' tenor weights make it slightly worse; (4) the subfinal homing
changes nothing measurable; (5) the run-to-run spread on the recitation
lines is one to two points (98 words).

Alternatives: (a) NO SOFT WEIGHT — the tables alone; recitation words
64 % on the reciting tone against 72 %, the B step 8.6 % against 7.1 %;
(b) KEEP the recitation words' reciting-tone weights and the B-step
weight, DROP the forcing draw, the other words' tenor weights and the
subfinal homing — the recitation share at the real chants', the B step
at the real chants', inner notes 7.2 % off; (c) KEEP EVERY WEIGHT, the
forcing included — recitation 65 %, runs too long; (d) REPLACE the kept
hand weights by counted tables (a recitation word's own table of the
reciting tone's repeats and departures) — not measured. Recommended: (b);
its costs, named: the kept weights are HAND VALUES on top of counted
tables, so they become the calibration phase's to fit, starting where
they stand; the repercussion dial loses its forcing draw — it still
raises the repeat's weight, but at 1.0 it no longer forces one held
recitation; inner notes above the reciting tone in recitation words 12.5
% against 16.7 %; the framing kinds' mix 3.3 % against 2.9 %; the
ordinary words' reciting tone stays short (seventy-ninth amendment, the
calibration phase's). LIMITATIONS: 98 recitation words; real word
outlines; within words only; the walker's register ceiling (a bound set
from outside the word) not modelled; the probe takes the corpus kind
"Tenor" as the recitation words; B is not told from B♭.

P2-10 ANSWERED 2026-11-02, "2A, but we need to keep everything tunable"
— (b): the recitation words' reciting-tone weights and the mutable-B
weight stay on at their present values (the calibration phase's to fit);
the forcing draw, the other words' reciting-tone weights and the homing
below the final are switched off at start; no weight is deleted, each
stays a slider (the forcing draw gets its own, off at start — a choice
named) — D294 eighty-first amendment. NEXT: the knob design for every
counted field (seventy-first and seventy-third amendments), measured
first; with it, whether the seventy-ninth amendment's fixed half strength
becomes tunable too.

**P2-11 (put 2026-11-02): THE SHAPE TABLES' KNOBS — how the contour table
and the apex-third table are made tunable.** The counted fields carry
low / typical / high knobs (seventy-first and seventy-third amendments);
the contour (drawn per range group, seventy-fourth amendment) and the apex
third (per contour class) are shares of kinds, with no low or high. His
words with the eighty-first amendment: "we need to keep everything
tunable." MEASURED first (throwaway awk probe over the contour and apex
tables of `WORD_MORPHOLOGY_ROWS.md`, kept in the session's scratch folder,
not committed; Level dropped — the range draw decides it — and the other
five classes renormalized; every ordered pair of modes 1–8 with 30 units or
more in a kind, 154 pairs, as for P2-3; mode A's table re-weighted by each
knob design as close as it will come to mode B's, the share misplaced;
noise = the expected misplacement of B's own sample, by the normal
approximation):

| | no edit | one SPREAD knob (from even to the commonest) | two NAMED knobs: DIRECTION and TURNING | a slider per share | noise |
|---|---:|---:|---:|---:|---:|
| contour | 16.1 % | 11.4 % | 6.3 % | 2.2 % | 7.2 % |

| | no edit | one EARLY–LATE knob | noise |
|---|---:|---:|---:|
| apex third | 9.8 % | 3.6 % | 5.9 % |

DIRECTION re-weights the rising classes (Ascent, Arch) against the falling
(Descent, Trough); TURNING the turning classes (Arch, Trough, Oscillation)
against the straight (Ascent, Descent). The per-share residue is the
classes mode A never has (a knob adds no value, seventy-third amendment
(2)). By kind, contour (no edit / spread / two named / noise): Initium
18.1 / 13.7 / 4.9 / 7.9; Body 7.4 / 5.9 / 2.6 / 4.5; Termination 22.0 /
16.4 / 7.8 / 8.6; InternalTermination 23.6 / 12.7 / 11.0 / 9.5; Mediatio
(6 pairs) 21.6 / 20.3 / 17.7 / 9.9; InternalMelisma (2 pairs) 11.8 / 9.4 /
6.3 / 9.5.

Findings: (1) the two named knobs carry any mode's contour table to within
noise of any other's, pooled — the modes differ along those two lines; one
spread knob does not; (2) InternalTermination and Mediatio stay above noise
with two knobs — their modes differ in more than direction and turning;
(3) one early–late knob does the same for the apex third; (4) a slider per
share reaches every table the row's classes allow, at about ten sliders
for the contour alone, each moving the others.

Alternatives: (a) A SLIDER PER SHARE; (b) ONE SPREAD KNOB per table; (c)
TWO NAMED KNOBS for the contour (direction, turning) and ONE for the apex
(early–late); (d) (c) up front and (a) behind it in an advanced list — the
named knobs act on the shares as the per-share sliders leave them.
Recommended (d), for "everything tunable". Costs named: two layers on one
table, so a share set by hand moves when a named knob moves; which classes
count as rising and which as turning is [DESIGNER]; Oscillation counts as
turning, neither rising nor falling. Choices named: every knob and slider
starts at "as counted" (no effect); the named knobs move every range
group's table together, and early–late every contour class's apex table,
as the ambitus knobs move every length band (seventy-second amendment
(5)); whether the seventy-eighth amendment's caveat covers the knobs (its
choice (c)) is put next. LIMITATIONS: proxy tables — the per-mode contour
table pooled over the range groups with Level dropped, not the per-group
tables the seventy-fourth amendment draws from; the apex pooled over
contour classes, not per class; the knobs fitted to whole-mode
differences, not to the small nudges they will mostly make; noise by the
normal approximation; Mediatio and InternalMelisma have few pairs.

His question with P2-11 (2026-11-02): "Do we know if the distribution of
shapes changes over [the] course of a phrase?" MEASURED (throwaway probe
`ZzPhrasePositionProbe.cs`, deleted; source kept local as
`Tests/Zylafaun.Tests/obj/ZzPhrasePositionProbe.kept.txt`, output
`zz-phrasepos.txt`; phrases ending at cadence words — Mediatio,
InternalTermination, Termination — 1,539 phrases; the 5,883 words of 2+
notes in phrases of 3+ words; modes 1–8 pooled; place = first word, the
inner words in thirds, last word):

| place in the phrase | words | Level | Ascent | Descent | Arch | apex early / middle / late | kinds |
|---|---:|---:|---:|---:|---:|---|---|
| first word | 889 | 29.2 % | 27.3 % | 20.0 % | 17.8 % | 33 / 27 / 39 % | Body 60 %, Initium 28 % |
| inner, early | 1,308 | 35.7 % | 21.4 % | 29.4 % | 9.3 % | 48 / 32 / 20 % | Body 94 % |
| inner, middle | 1,398 | 32.7 % | 21.4 % | 32.8 % | 8.2 % | 53 / 26 / 21 % | Body 97 % |
| inner, late | 1,339 | 33.0 % | 22.6 % | 31.5 % | 8.6 % | 48 / 31 / 21 % | Body 99 % |
| last word | 949 | 37.2 % | 10.7 % | 37.5 % | 10.3 % | 65 / 24 / 11 % | the three cadence kinds |

Body words alone, by the same places: Level 33–38 %, Ascent 21–22 %,
Descent 30–33 %, Arch 7–8 %, apex early 48–54 % — the same table from the
phrase's first word to its last inner word (phrases of 6+ words alike).
Held out (five folds by chant), the contour of a word is guessed no better
with its place in the phrase than with its kind alone (2.010 bits per word
both; kind and mode 1.998); the apex third alike (1.401 against 1.399).

Answer: YES, the shapes change over a phrase — the first word rises and
arches more and peaks late, the last word falls and peaks early, the
middle stays steady — and the change is ALREADY CARRIED BY THE WORD KINDS
(the opening and cadence kinds sit at those places and have their own
tables); within a kind, the place in the phrase adds nothing. No knob or
table by place in the phrase is called for. LIMITATIONS: the corpus
measurement's own kind classifier decides the kinds, so a word's place
and its kind are not independent evidence; modes pooled; the Body words
that open a phrase after a cadence were not split from those opening a
chant.

P2-11 ANSWERED 2026-11-02, "yes, 4A" — (d): the named knobs up front
(contour: direction and turning; apex third: early–late), a slider for
every share behind them; all re-weight, all start at "as counted" — D294
eighty-second amendment. NEXT: whether the seventy-eighth amendment's
caveat (for creative violations, not correction) covers the knobs — the
counted fields' and the shape tables' (its choice (c)).

**P2-12 (put 2026-11-02): DOES THE CAVEAT COVER THE KNOBS?** A question of
principle; no count settles it. Every knob starts at "as counted", so any
move departs from the real chants. Alternatives: (a) YES — every knob and
slider of the tables carries the seventy-eighth amendment's caveat; the
calibration phase never moves one, so "as counted" always means the real
chants; (b) NO — the knobs are plain tuning, and the calibration phase may
set them to pull the generator's output toward the real chants; (c) YES
for the user, plus a hidden correction layer under each table, owned by
the calibration phase. Recommended (a); cost named: the calibration phase
then corrects through the hand values only (the soft weights kept on by
the eighty-first amendment, the inner-notes table's strength, the blend
strengths) unless Phase 4 rules otherwise — how it corrects is Phase 4's
to decide.

P2-12 ANSWERED 2026-11-02, "1a. Okay, let's try that." — (a): every knob
and slider on the tables carries the caveat; calibration never moves one;
"as counted" always means the real chants — D294 eighty-third amendment.
NEXT: the move-after-move table's knobs and the inner-notes table's
(seventy-seventh amendment (5), seventy-ninth (5)), and whether his "keep
everything tunable" makes the seventy-ninth amendment's fixed half
strength tunable (its choice (a)), measured first.

**P2-13 (put 2026-11-02): THE MOVE-AFTER-MOVE TABLE'S KNOBS.** The table
(seventy-seventh amendment) holds, per word kind and mode, six lines — the
previous move: none, repeat, step up, step down, third or more up, third
or more down — each the shares of the next move, a repeat to a fifth up
or down (nine cells; 54 per table). Its point (5) made the walker's leap
and interval-size sliders knobs that re-weight the lines, "how many knobs
each line carries … designed with him"; under the eighty-third amendment
every such knob is for creative departures and starts at "as counted".
MEASURED first (throwaway probe `ZzMoveKnobsProbe.cs`, deleted; source
kept local as `Tests/Zylafaun.Tests/obj/ZzMoveKnobsProbe.kept.txt`, output
`zz-moveknobs.txt`; the 6,755 words of 2+ notes, modes 1–8; every ordered
pair of modes with 30+ words in a kind, 154 pairs; mode A's table
re-weighted by each design as close as it will come to mode B's, the share
misplaced, lines weighted by B's moves). The FLOOR is new here: the same
comparison when A and B are drawn at their own sizes from one pooled table
— what a design scores when there is NO real difference. (P2-11's "noise"
counted B's sampling only and so read low; its finding holds the more.)

| design | knobs | real pairs | floor | above the floor |
|---|---:|---:|---:|---:|
| no edit | 0 | 16.7 % | 12.7 % | 4.0 |
| SIZE (repeat, step, third, fourth, fifth — the old interval sliders) | 4 | 14.3 % | 11.5 % | 2.8 |
| FOUR NAMED: repeat, leap width, up–down, turn back–carry on | 4 | 13.0 % | 10.4 % | 2.6 |
| SIZE + up–down + turn back–carry on | 6 | 12.6 % | 10.2 % | 2.4 |
| FIVE NAMED: the four + turn back after a leap | 5 | 12.4 % | 10.0 % | 2.4 |
| a slider per cell (residue: cells A never has) | 54 | 1.8 % | 1.1 % | — |

(The knobs act on every line together. Leap width is graded: a third once,
a fourth twice, a fifth three times; turn back–carry on acts on the lines
after a moving note, the after-a-leap knob on the two lines after a third
or more.) By kind, above the floor with no edit and with the five named
knobs: Body 3.4 → 2.2, Initium 5.9 → 4.0, Termination 4.6 → 2.9,
InternalTermination 2.9 → 1.2, Mediatio (6 pairs) 1.1 → 1.2.

Findings: (1) the modes' move tables differ only a little — 4 points above
the floor; (2) no handful of
knobs captures that difference: the best closes about 40 % of it, the old
interval sliders 30 %; what differs lives in single cells of single lines;
(3) the named knobs beat the old size sliders at the same count; adding
size knobs to them gains nothing.

Alternatives: (a) A SLIDER PER CELL (54 per table); (b) THE OLD INTERVAL
SLIDERS as knobs (repeat, step, third, fourth, fifth — the seventy-seventh
amendment's named choice); (c) FIVE NAMED KNOBS: repeat, leap width,
up–down, turn back–carry on, turn back after a leap; (d) (c) up front and
(a) behind it in an advanced list, as the eighty-second amendment rules
for the shape tables. Recommended (d), for "everything tunable". Costs
named: 54 hidden sliders per table, shown only on asking; the old
interval sliders and the leap-compensation slider are replaced, not kept
(their musical meaning survives in leap width and turn back after a
leap); a cell set by hand moves when a named knob moves. Choices named:
the named knobs act on every line of the table and on every kind and mode
row they are set for, as the shape knobs do; all start at "as counted".
LIMITATIONS: mode pairs within a kind, not small nudges; the floor from
one draw per pair; moves wider than a fifth folded into the fifth.

MEASURED WITH IT, for P2-14 next — THE INNER-NOTES TABLE (seventy-ninth
amendment): kind A's table re-weighted toward kind B's in the SAME mode
(same final, same reciting tone; 106 ordered pairs of kinds with 30+ words):

| design | knobs | real pairs | floor | above the floor |
|---|---:|---:|---:|---:|
| no edit | 0 | 37.9 % | 8.0 % | 29.9 |
| LOW / TYPICAL / HIGH set to B's P10 / median / P90 (the counted fields' rule) | 3 | 29.6 % | 16.5 % | 13.1 |
| THREE NAMED: the final (and its octaves), the reciting tone, high–low | 3 | 18.4 % | 5.3 % | 13.1 |
| FOUR NAMED: the three + narrow–wide | 4 | 16.7 % | 4.9 % | 11.8 |
| low / typical / high, then the four named | 7 | 15.2 % | 7.6 % | 7.6 |
| a slider per degree (residue: degrees A never has) | ~20 | 6.3 % | 0.4 % | — |

Findings: (1) the kinds' inner-note tables differ greatly within a mode;
(2) the four named knobs close about 60 % of it; (3) low / typical / high
alone does poorly and, with no real difference, makes the table worse (its
floor 16.5 % against 8.0 %): it forces the target's noisy quantiles onto
the table.

P2-13 ANSWERED 2026-11-02, "4a" — (d): five named knobs up front (repeat,
leap width, up–down, turn back–carry on, turn back after a leap), a slider
for every cell behind; the old interval and leap-compensation sliders
replaced — D294 eighty-fourth amendment.

**P2-14 (put 2026-11-02): THE INNER-NOTES TABLE'S KNOBS** (measured above,
with P2-13). The table (seventy-ninth amendment) holds, per word kind and
mode, the shares of the degrees a word's inner notes sit on, weighed into
the walker's fill at half strength. Alternatives: (a) A SLIDER PER DEGREE
(about twenty per table); (b) LOW / TYPICAL / HIGH, the counted fields'
rule — measured poorly, and harmful where there is no real difference;
(c) FOUR NAMED KNOBS: the final (and its octaves), the reciting tone,
high–low, narrow–wide — about 60 % of the kinds' differences; (d) (c) up
front and (a) behind, as the eighty-second and eighty-fourth amendments
rule. Recommended (d). Choice named with it, for "keep everything
tunable": the seventy-ninth amendment's fixed HALF STRENGTH becomes a
slider — a hand value, the calibration phase's to fit, without the caveat
(eighty-third amendment (4) and choice (a)), starting at half.

P2-14 ANSWERED 2026-11-02, "4a" — (d): four named knobs up front (toward
the final, toward the reciting tone, high–low, narrow–wide), a slider for
every degree behind; the half strength a slider, calibration's hand value
— D294 eighty-fifth amendment. Every table of the profile now has its
knobs ruled. NEXT: the five closing kinds' rows in the record (measured
over the Cantus Database folder, fifty-fourth to seventieth amendments),
measured first.

**P2-15 (put 2026-11-02): THE FIVE CLOSING KINDS' TABLES.** Their
outlines and closing figures are ruled (the fifty-ninth, sixty-second,
sixty-fifth, sixty-sixth and seventieth amendments: the profile sets the
outline, the cells the figure). Phase 2 added tables they were never
measured for — the move-after-move table, the inner-notes table — and
their rows are thin: per mode few reach 30 units, and four of the five
lean on one manuscript. MEASURED first (throwaway probe
`ZzClosingRowsProbe.cs`, deleted; source kept local as
`Tests/Zylafaun.Tests/obj/ZzClosingRowsProbe.kept.txt`, output
`zz-closingrows.txt`; the units of the four measurement services over the
Cantus Database folder; held out five folds by unit; the surprise of each
held-out next move and inner note, bits, lower = better guessed) under:
OWN — the kind's mode row on its all-modes row at 30 (the standing rule;
the Amen one global row); BORROWED — the nearest catalogue kind's tables
(Initium for the verse opening, Termination for the four closings); OWN ON
BORROWED — the kind's own rows with the borrowed table as their prior:

| kind | units | modes with 30+ | one manuscript's share | next move: own / borrowed / own on borrowed | inner note: own / borrowed / own on borrowed |
|---|---:|---:|---:|---|---|
| HighOpening (verse opening) | 214 | 3 | 92 % | 2.378 / 2.604 / 2.379 | 2.800 / 3.340 / 2.801 |
| ConjunctiveClosure (psalm-tone ending) | 8,060 | 8 | 20 % | 1.206 / 2.177 / 1.207 | 1.902 / 4.380 / 1.902 |
| SoftDescentClosure (gradual verse) | 136 | 2 | 85 % | 2.195 / 2.838 / 2.193 | 2.571 / 3.812 / 2.569 |
| FinalisLandingClosure (tract) | 130 | 2 | 95 % | 2.152 / 2.464 / 2.152 | 2.389 / 3.033 / 2.391 |
| EmphaticFinalisLandingClosure (Amen) | 53 | 1 | 66 % | 1.796 / 1.978 / 1.625 | 3.534 / 3.073 / 3.111 (45 notes) |

Findings: (1) the four kinds of 130 units or more are guessed far better by
their own tables than by the nearest catalogue kind's — they are their own
kinds; the borrowed prior beneath their own rows changes nothing; (2) the
Amen, 53 units, is guessed better with the borrowed table beneath its own
(moves 1.625 against 1.796); its inner notes too few to judge.

Alternatives: (a) OWN tables for all five (the standing rule); (b)
BORROWED tables for all five; (c) OWN ON BORROWED for all five — the
nearest catalogue kind's same-mode table as one more prior beneath the
kind's all-modes row, at 30; (d) own for the four, own on borrowed for
the Amen. Recommended (c): one rule, never worse than own by more than
the run's last digit, and it helps the thin Amen. Costs named: one more
level in the blend chain; the nearest kind is [DESIGNER] (Initium for the
verse opening, Termination for the four closings). LIMITATIONS: held out
by unit, not by manuscript, so a manuscript's own habits are not caught
(ISS-247) — 85–95 % of three kinds' units are one manuscript's; the blend
counted in moves and notes, not words; the outline fields (note count,
range, contour) not tested here — their rows stand as measured.

P2-15 ANSWERED 2026-11-02, "3a" — (c): own tables for all five, the
nearest catalogue kind's same-mode table as a prior beneath their own
all-modes row — D294 eighty-sixth amendment.

**P2-16 (put 2026-11-02): WHERE ON THE SUITE TREE CAN THE PROFILE'S KNOBS
BE SET?** Phase 2's plan names "sparse per-node overrides on the suite
tree" in the WalkerParameters pattern (D229): the suite holds the full
walker record; a unit may carry a SPARSE override (only the knobs it
names; the rest inherited), and a phrase likewise inside its contour
overrides; the recipe captures all three; no screen writes the unit or
phrase overrides yet. No count can settle this; it is structure.
Alternatives: (a) the SUITE only — one setting of every knob per suite;
(b) the suite and each UNIT; (c) the suite, each unit and each PHRASE —
the walker's own chain, so one mechanism serves both; (d) as (c), and
each override may also REPLACE a measured table for its subtree.
Recommended (c). Choices named with it: an override is keyed by word kind
("all kinds" allowed) and names only the knobs and sliders it changes;
the nearest override wins (phrase over unit over suite); (d)'s table
replacement is left out — the per-share, per-cell and per-degree sliders
already reshape a table, and the measured library stays one; overrides
carry the caveat (eighty-third amendment) as their knobs do.

P2-16 ANSWERED 2026-11-02, "3a" — (c): suite, unit and phrase, sparse,
keyed by word kind, nearest wins — D294 eighty-seventh amendment.

**P2-17 (put 2026-11-02): RECIPE CAPTURE AND SEED-STABLE REHYDRATION —
what a saved recipe holds of the profile.** The recipe today
(`ChantGenerationRecipe`) holds SETTINGS only — seed, dials, the walker
record, the unit and phrase overrides — "seed + dials + this record = the
output"; the corpus-derived tables the generator reads (initium figures,
cadence cells) come from the app's current data, so a re-measured table
already changes what an old recipe regenerates. A saved melody asset keeps
its NOTES (its bars) beside the recipe, so nothing made is ever lost; the
recipe matters when a piece is regenerated from its seed — reopened, a
slider moved, generated again. MEASURED first (throwaway probe
`ZzSnapshotSizeProbe.cs`, deleted; source kept local as
`Tests/Zylafaun.Tests/obj/ZzSnapshotSizeProbe.kept.txt`): the profile's
tables — 112 rows of kind × scope (the catalogue kinds and the five
closing kinds, modes 1–8 and all modes), each with note count, ambitus by
length band, entry, exit, contour and apex by range group, six move
lines, inner notes — hold 8,676 nonzero cells, 82 KB as plain JSON (the
join and closing-figure tables not counted; call it 100 KB). The closing
kinds' tables are counted from a corpus folder OUTSIDE the trees, so the
app must ship the library as a generated data file in any case.
Alternatives: (a) SETTINGS ONLY — tables from the app's current library;
a re-measured library changes what old recipes regenerate (as today);
(b) SETTINGS + LIBRARY VERSION — every shipped library version is kept in
the app (about 100 KB each) and a recipe names the one it used, so it
regenerates exactly; (c) SETTINGS + FULL COPY — each recipe carries its
own copy of the tables, about 100 KB per piece; (d) SETTINGS +
FINGERPRINT — the recipe records a short fingerprint of the tables; on
regenerating with a changed library he is told the piece will come out
differently. Recommended (b), with (d)'s fingerprint kept inside it so a
damaged or edited kept version is caught. Costs named: the app carries
every past library version; a version cannot be dropped while a saved
piece names it. LIMITATIONS: a change to the GENERATOR's code still
changes what an old seed regenerates under any of these — the stored
notes are the only full guarantee; the size measured in nonzero counts as
plain JSON, not as the shipped format.

P2-17 ANSWERED 2026-11-02, "2a" — (b): settings and the library version
in the recipe; every shipped version kept, each with a fingerprint — D294
eighty-eighth amendment. THE PHASE 2 QUESTIONS ARE DONE, but for the kinds
with no corpus rows (filed low).

### THE RECORD AS RULED (summary, 2026-11-02; the amendments are the authority)

1. ROWS — one per word kind × scope (modes 1–8 and all modes). The
   catalogue kinds counted from the catalogue; the five closing kinds from
   the Cantus Database folder. A thin row blends with its kind's all-modes
   row at 30 words (72nd); the closing kinds' move and inner-notes tables
   have the nearest catalogue kind's same-mode table beneath (86th).
2. THE DRAW, per word — note count, then the range from its length band's
   table (1–3, 4–8, 9+ notes), then the contour from its range group's
   table (a step or less, two or three, four or more), then the apex third
   per contour class (72nd, 74th).
3. PLACEMENT — start and end notes placed together from the mode's tables,
   weighted by the join from the previous word's last note (75th); the
   register band follows from the placement, a calibration target (76th).
4. THE FILL — the walker held to the drawn shape (77th), weighing each next
   note by the move-after-move table (six lines by the previous move) times
   the inner-notes table at a strength slider starting at half (79th,
   85th). Hard: nothing wider than a fifth; the tritone between neighbours
   and the framed tritone (78th, 80th). Every other old rule a dial, off at
   start (78th, 80th). Soft weights: the recitation words' reciting-tone
   weights and the mutable-B weight on; the forcing draw, the other words'
   reciting-tone weights and the homing below the final sliders set to
   no effect (81st).
5. KNOBS — counted fields: low / typical / high, re-weighting (71st, 73rd);
   contour: direction and turning; apex: early–late; per-share sliders
   behind (82nd); move table: repeat, leap width, up–down, turn back–carry
   on, turn back after a leap; per-cell sliders behind (84th); inner notes:
   toward the final, toward the reciting tone, high–low, narrow–wide;
   per-degree sliders behind (85th). Every knob re-weights, starts at "as
   counted" and carries the caveat; the calibration phase never moves one;
   the hand values are calibration's (83rd).
6. OVERRIDES — the suite holds every setting; a unit and a phrase carry
   sparse overrides keyed by word kind; the nearest wins (87th).
7. RECIPE — settings and the library version; the library shipped as a
   generated data file, every version kept, each fingerprinted (88th).
8. FILED LOW — Preparatio, Inventio, Transitus, CadentialExtension (no
   corpus rows); ISS-247 (one-manuscript kinds), ISS-249 (the tokenizer).

### THE RECORD BUILT (2026-11-02, his "1a": the record only, no change to what the generator plays)

Code under `Services/Generators/GregorianChant/Structure/Morphology/Profile/`:
`WordMorphologyLibrary` (rows), `WordMorphologyLibraryBuilder` (from the
measurement services), `WordMorphologyLibraryStore` (versions beside the
exe, fingerprint checked), `WordMorphologySettings` and its resolver (the
knobs; nearest wins), `WordMorphologyReweighting` (the arithmetic),
`WordMorphologyTables` (one kind's tables in one mode, as the generator is
to read them). The measurement counts the new tables in
`WordMeasurement/WordShapeTableAccumulator.cs`, through the accumulator all
the services share; the reports are unchanged. Library version 1:
`Resources/WordMorphology/word-morphology-library-v1.json`, 120 rows,
145 KB. On the suite tree: `ChantSuiteNode.WordMorphology` and
`.WordMorphologyLibraryVersion`, `ChantUnitNode.WordMorphologyOverride`,
`PhraseContourOverrides.WordMorphology`; the recipe captures all of them.
Tests: `WordMorphologyLibraryTests`, `WordMorphologyProfileTests`,
`WordMorphologyRecipeTests`; the full suite 4,146 green. LOOSE_ENDS row:
the profile is built but nothing reads it yet.

CHOICES MADE IN BUILDING, named for him to change:
(a) NOTE COUNT, ENTRY, EXIT take the mode's row where it has 30 words, else
the all-modes row — the standing switch (seventy-first amendment (1)); the
ambitus, contour, apex, move and inner-notes tables BLEND at 30, as their
amendments rule; (b) a counted field's table stays exactly as counted until
a knob is moved off its measured value; from the first move the four
regions take 10 / 40 / 40 / 10 %, so the first small move can shift the
table more than its size suggests; (c) a NAMED KNOB is a number, 0 = as
counted, +1 multiplies its favoured end by about 2.7; a positive value
moves toward the first-named end (rising, arched, early, more repeats,
wider leaps, up, turning back, toward the final, toward the reciting tone,
higher, narrower); (d) at one node a kind's own setting beats that node's
"all kinds" setting; (e) the JOIN is a word's first note minus the note
just before it in its melody, whatever word that note lies in; the Amen's
units carry no note before them, so the Amen reads Termination's join;
(f) the AMEN's balanced weights are rescaled to sum to its kept units (53),
so its row enters a blend with its true number of words; (g) moves wider
than an octave are counted at an octave in the library (the fill allows
nothing wider than a fifth regardless); (h) the library's rows are the
modes 1–8 and all modes; the mode-0 annex and the verse classes are left
out; (i) each closing kind's stored figures are kept as its measurement
lists them, the differentia endings and the opening figures from the
final, the closing figures from the landing; (j) the 30 of the move and
inner-notes blends is counted in moves and notes.

## PHASE 3 — GENERATE (begun 2026-11-02, his "yes"; D294 eighty-ninth amendment)

The ten building choices (a)–(j) above stand as his, to change at any time.

### THE WORD FROM THE PROFILE (built 2026-11-02, NOT connected)

`Profile/ProfileWordGenerator.cs` draws a word's shape — note count (or the
caller's), range from the length band's table, contour from the range
group's, apex third from the contour class's, each table cut to what the
earlier draws leave possible — then places the first and last notes together
from the entry and exit tables (each counted from its anchor: the final, the
tenor axis, the word's own landing, the psalm-tone tenor), the pairs that
clash with the shape removed, the rest weighted by the join from the previous
note. `Profile/HeldWordFill.cs` fills between them: every way of finishing
the word under its outline is counted before each note, and the next note is
drawn in proportion to its weight (the move-after-move line × the inner-notes
share to the strength × the recitation words' reciting-tone weights × the
mutable-B weight) times the ways of finishing from it. Hard: nothing wider
than a fifth, no tritone between neighbours, no framed tritone. An outline no
line fills gives back its ends, then its shape, to be drawn again. Test
`ProfileWordGeneratorTests`: 2,400 words, twelve kinds, modes 1–8 — every
word keeps its outline and the hard rules; the same seed gives the same word;
a given note count and last note are kept; a recitation word's inner notes
sit on the reciting tone. About 2.5 ms a word.

CHOICES MADE IN BUILDING IT, named for him to change:
(k) every note stays inside the mode's ambitus, as the walker's notes do;
(l) a join wider than a fifth, or a tritone, is refused, as the walker
refuses it at a seam; where the join table leaves no first note possible for
any shape drawn — the thin kinds, Cauda at 24 words, after a high previous
note — the join is dropped for that word (before this, 29 of 2,400 test words
could not be made, 28 of them Cauda); (m) a move or an inner note the tables
never counted is never drawn — no smoothing (the probes added a tenth of a
count to every cell); (n) a filled word that frames a tritone is refused
whole and filled again, up to 20 times; (o) a word nothing can be made for
(12 shapes, 8 placements each) is reported to the caller as not made; what
the generator does then is decided with the connection; (p) the recitation
word's repeat weight acts while the reciting tone has sounded fewer than
three times running, as the walker's run cap and the P2-10 probe had it;
(q) an exit counted from another word's note (the psalm-tone ending's, from
the antiphon's opening) is left free when that note is not given — the
psalm-tone ending is drawn whole from its measured endings, so this arises
only if the fill is asked for one; (r) the switched-off dials and sliders of
the seventy-eighth, eightieth and eighty-first amendments are not built yet:
at their starting value they have no effect, so the fill is what they give at
start.

**P3-1 (put 2026-11-02): WHO DECIDES A WORD'S NOTE COUNT?** Today the
generator reads a word's LENGTH on the timeline (its duration, in quarter
notes) as its note count — rounded, held between 2 and 10 — and after
generating writes the length back from the rhythm (the loop of ISS-111).
MEASURED first (throwaway probe, deleted; the generator called directly on
the default words of every phrase type, modes 1–8, six seeds, three units of
four phrases): every default word length (0.8 to 2.5) rounds to a request of
2 notes; the first run gives Initium, Tenor and Cauda 2 notes (median), the
run after the write-back 4; the cadence words come to 5–7 with their cells
and approaches (Mediatio 6, Preparatio 6, Termination 5). The profile's
counts (all modes, median and P10–P90): Initium 7 (2–19), Tenor 5 (4–9),
Cauda 19 (10–41), Termination 4 (2–7), Mediatio 4 (1–6), the psalm-tone
ending 8 (7–13). Alternatives: (a) THE PROFILE DRAWS IT — the timeline length
is no longer read as a note count; it follows from the notes and the rhythm,
written back as now; (b) THE TIMELINE LENGTH DECIDES, as now — the profile's
note-count tables unused, the length band read from the given count;
(c) A NOTE COUNT ON THE WORD — a new field on each word, empty unless the
user sets it; empty, the profile draws; the timeline length is no longer
read; (d) THE LENGTH WHERE THE USER HAS RESIZED THE WORD, else the profile —
no count field, but each word remembers whether it was resized by hand.
Recommended: (c) — the profile's counts by default, the user's count where he
sets one, kept apart from the timeline length so the generator no longer
reads what it writes (ISS-111's option (b)). Its cost, named: resizing a word
on the timeline no longer changes its note count; whether a resize should
also set the new field is a separate choice. LIMITATIONS: the generator
called directly, not through the studio window's tree completion; default
word lengths only, no hand-resized words; whole-word note counts, the
cadence words' cells included.

P3-1 ANSWERED 2026-11-02, "profile draws the count." — (a): D294 ninetieth
amendment. The profile draws every word's note count, reshaped by the
note-count knobs at the suite, unit or phrase; the timeline length is no
longer read as a count. No per-word count field.

His question with the answer: "And the profile is context-aware in terms of
word position in the phrase? Verify, please." VERIFIED by reading the code
and by two throwaway probes (deleted; sources kept local as
`Tests/Zylafaun.Tests/obj/ZzNoteCountPlaceProbe.kept.txt` and
`ZzPhrasePositionProbe2.kept.txt`, outputs `zz-notecountplace.txt` and
`zz-phrasepos2.txt`; phrases ending at cadence words, 1,387 phrases, modes
1–8):

- The library's rows are keyed by WORD KIND and MODE only
  (`WordMorphologyLibraryRow`). A word's place reaches the profile in two
  ways: its KIND (the corpus classifier assigns kinds by place — Initium =
  the chant's opening span, Termination = its last word, Mediatio and the
  interior close on the final = the ends of interior phrases, Tenor = a
  recitation run, Body = every other interior word) and the JOIN (a word's
  first note weighed by the previous word's last note, seventy-fifth
  amendment). Per-phrase settings (eighty-seventh) can reshape a phrase's
  tables by hand.
- Within a kind, the place in the phrase is not used, and it adds nothing.
  Note count, Body words: median 3 notes at the phrase's first word and at
  every inner third (means 3.1 to 3.4). Held out (five folds by chant), the
  note count is guessed no better with the place: 2.903 bits a word by kind
  alone, 2.918 with the place (Body alone 2.798 against 2.810).
- The P2-11 shape measurement had a FAULT, now corrected: it took the words
  in the order the classifier stores them — the merged recitation words
  first, the melisma overlays last — not in melody order, so some
  recitation words were counted in the wrong phrase, and the overlays as
  words. Re-run in melody order with the overlays left out: the same answer
  (contour 2.004 bits by kind alone, 2.004 with the place; apex 1.398
  against 1.396); the first word still rises and arches more (Ascent 29 %,
  Arch 18 %, apex late 44 %) because 37 % of first words are Initium words;
  Body words alone the same at every place.
- ONE GAP: a later phrase does not open with an Initium in the corpus. The
  chant's first phrase opens with its Initium (100 %, median 7 notes, range
  median 4 steps); a phrase after a cadence opens with a Body word 92 % of
  the time (median 3 notes, range 2), the rest closes and recitation. The
  studio's phrase templates put an Initium at the head of every opening
  phrase type, of three medial ones (Ascending Medial, Elaborative,
  Formulaic Recitation), of Inventio and of the fallback template, wherever
  in the unit such a phrase stands — and the studio has one Termination kind where the library
  has two rows (the chant's final close, and the interior close on the
  final, eleventh amendment). So which row a studio word reads is a
  connection decision: P3-2.

**P3-2 (put 2026-11-02): WHICH ROW OF THE PROFILE DOES A STUDIO WORD READ?**
Alternatives: (a) BY ITS KIND ALONE — every Initium reads the Initium row,
every Termination the Termination row; cost: a medial phrase opens with the
chant opening's word (median 7 notes against 3, wider, rising and arching,
apex late), and an interior close takes the final close's tables; (b) BY
ITS KIND AND ITS PLACE IN ITS UNIT — an Initium in the unit's first phrase
reads the Initium row, an Initium heading a later phrase reads the Body
row; a Termination ending the unit's last phrase reads the Termination row,
one ending an earlier phrase reads the interior close's row; the studio's
kinds and templates are unchanged, only the lookup; cost: a word labelled
Initium on a later phrase is generated as a body word; (c) AS (b), AND THE
STUDIO'S KINDS CORRECTED — the medial phrase types' templates take a Body
word where they now have an Initium, and the interior close becomes a
studio kind of its own, so the timeline shows what is generated; cost: a
change to the phrase templates and to the word-kind list (a data-model
change), and saved pieces holding an Initium on a later phrase are read by
the new rule; (d) A ROW OF ITS OWN for a later phrase's first word —
measured: those words are Body words with Body's counts and shapes, so the
row would equal the Body row; not recommended. Recommended: (b) — it follows
the corpus, changes no stored shape, and keeps the templates; (c) is (b)
plus an honest label, at the price of a data-model change he would design
with me. LIMITATIONS: "its unit" is the chant on the suite tree; a hymn's
later stanzas and a responsory's verse are not separated here (the verse
opening already has its own kind); the corpus classifier, not an
independent reading, decides which corpus words are Initium.

P3-2 ANSWERED 2026-11-02, "2b" — (b): D294 ninety-first amendment. BUILT,
not connected: `Profile/WordProfileRow.cs` — `RowOf(kind, phraseOpensUnit,
phraseClosesUnit)` and `RowOf(word, phrase, unit)`, `PlaceOf(phrase, unit)`;
test `WordProfileRowTests`. CHOICES MADE IN BUILDING, his to change: (s) the
unit's first and last phrases are its first and last phrase children, a hole
phrase among them (as the final cadence is placed today, ISS-061); a unit of
one phrase is both; (t) the word takes the tables AND the knobs of the row it
reads; (u) the studio's kinds, templates and labels are unchanged.

**Measured for plan question 5b (the cadence words' cells), 2026-11-02**
(throwaway probes, deleted; sources kept local as
`Tests/Zylafaun.Tests/obj/ZzCellEndingProbe.kept.txt` and
`ZzProfileEndingProbe.kept.txt`, outputs `zz-cellending.txt` and
`zz-profileending.txt`; catalogue corpus, modes 1–8):

- THE BUILT-IN CELLS against the corpus's cadence words' last notes (the
  3-note cell / its last 2 notes): the Termination ending a chant 9 % / 16 %
  — its commonest endings are the DOUBLED final, (1,0,0) and (−1,0,0), 27 %
  and 15 % in mode 1, which no built-in cell has; the interior close on the
  final 31 % / 65 %; Mediatio 19 % / 58 %. Every cadence word lands on its
  cell's target note (the classifier's definition makes this so).
- THE PROFILE'S WORD ALONE, NO CELL (2,000 words per kind and mode, no
  join): its last three notes against the corpus's, as a distance (half the
  summed share differences; 0 = the same): the chant-ending Termination
  0.38–0.52 in the modes of 68+ words against a split-half floor of
  0.15–0.26; the interior close 0.34–0.38 against 0.14–0.29; Mediatio
  modes 1, 7, 8 0.25–0.41 against 0.20–0.33. The profile does not make the
  doubled final at its rate, and gives the interior close's (2,1,0) half as
  often as the corpus (mode 1: 24 % against 51 %). Read: the closing figures
  are not carried by the move tables; they need the stored three-note
  figures the twenty-eighth amendment and D393's second clarification
  already rule (the corpus-derived Gregorian cells). 5b is put after P3-3.
- A FAULT FOUND ON THE WAY: the profile's Mediatio in modes 2, 3 and 4
  landed on degree 4 — in modes 3 and 4 the note B — instead of the mode's
  reciting tone. Cause: choice (a) of THE RECORD BUILT (the seventy-first
  amendment's standing switch) gives a row under 30 words the ALL-MODES
  entry and exit tables; a table counted from the FINAL, pooled over modes
  whose reciting tones stand on different degrees, lands where the large
  modes land. Measured over every row under 30 words (PowerShell over the
  library, output `zz-thinswitch.txt` and `zz-thinremedy.txt`): the share of
  the table drawn from that falls on notes the mode's own words never use —
  Mediatio exit, modes 2, 3, 4, 6: 82–93 % (the mode's own words land 100 %
  on its reciting tone: F, C, A, A); High Opening exit, modes 2, 6, 8:
  35–58 %, entry mode 4: 77 %; Initium exit mode 6: 52 %; the closes on the
  final 0 % (every mode lands on the final). Tables counted from the
  reciting tone or from the word's own landing pool without this fault.

**P3-3 (put 2026-11-02): WHERE DOES A THIN ROW TAKE ITS FIRST AND LAST
NOTES?** Alternatives, with the share of drawn notes the mode's own words
never use (Mediatio's landing, modes 2–4 / High Opening's landing, modes
2, 6 and 8): (a) THE MODE'S OWN WORDS ALWAYS, however few — the switch kept for
the note count only — 0 % / 0 %; cost: a row of a few words offers only
the first and last notes those words used (Mediatio mode 6: three words,
one landing); (b) THE MODES SHARING ITS RECITING TONE'S PLACE (2 and 6; 4
and 8; 1, 5 and 7; 3 alone), the mode's own words when that pool is still
under 30 — 0 % / 0–14 %, but High Opening's start in mode 4 borrows mode
8's (38 %); (c) BLENDED with the all-modes table by word count, as the
shape tables are — 46–53 % / 25–36 %; (d) AS NOW, the all-modes table —
82–93 % / 35–58 %. Recommended: (a) — the first and last notes carry the
mode's identity, and only the mode's own words place them right. LIMITATIONS:
"never used" is measured against the few words a thin row has, so it
counts a note the mode might use but its words happen not to; the note
count's switch is not examined here (counts pool across modes without a
landing to place); the change alters what the profile's words would be,
nothing the generator plays, since nothing is connected.

P3-3 ANSWERED 2026-11-02, "1b." — (a): D294 ninety-second amendment. BUILT
in `WordMorphologyTables.Resolve` (entry and exit from the mode's own row
whenever it has one); test `AThinRow_TakesItsFirstAndLastNotes_FromTheModesOwnWords`.
CHOICE MADE IN BUILDING, his to change: (v) the shape is drawn only among
shapes some allowed pair of first and last notes can carry
(`ProfileWordGenerator.DrawShape` with the pairs from `Ends`). Words the
generator's test cannot make: 22 of 2,400, all in rows of 15 words or fewer
where the previous note lay more than a fifth from every first note the
row's words used — choice (o), with the connection.

**P3-4 (put 2026-11-02; the plan's 5b): HOW IS A CADENCE WORD'S CLOSING
FIGURE MADE once the profile is connected?** Standing rulings it must meet:
a cadence cell is the three-note closing figure (twenty-eighth amendment);
the Gregorian cells are the corpus-derived three-note figures keyed by mode
and cadence kind, weighted by their corpus counts, chosen against the user's
cells by a three-way switch (D393 second clarification; NOT BUILT); the
approach is a region of about six notes before the figure (twenty-seventh;
NOT BUILT). Measured (above, "Measured for plan question 5b"): the built-in
cells end 9 % of chant-ending words, the profile alone misses the closing
figures at 2–3 times the noise floor. Alternatives: (a) FIGURE FIRST — the
figure drawn from the Gregorian figures of the word's kind and mode by
corpus weight (or from the user's cells, by the switch); the profile then
draws the word's note count and shape and fills the notes before the
figure, its last note held to the figure's first; (b) SHAPE FIRST, FIGURE
CHOSEN TO FIT — the profile draws the whole outline and its last note, and
the figure is drawn among those the outline can end with; (c) NO FIGURES —
the profile alone; (d) AS NOW — the two built-in cells per mode, the
profile filling before them. Recommended: (a) — the figures come out at the
corpus's own rates by construction, and it is the order the standing
rulings already assume (the region is counted back from the figure; the
switch chooses where the figure comes from). Costs named: the Gregorian
figure store must be built first (D393's item 2); the profile's exit table
and its last moves do not act on a cadence word's last three notes; a
cadence word drawn shorter than its figure needs a rule (the corpus's
chant-ending Termination has 2 notes in 19 % of words). LIMITATIONS: (a)
and (b) were not simulated; the region of the twenty-seventh amendment is
a later build and changes the notes before the figure again.

P3-4 ANSWERED 2026-11-02, "1b", with his change: "Rather than a switch a
slider that probabilistically slides from one to the other. Other than
that, it looks good to go. Implement it." — D294 ninety-third amendment and
D393 first amendment. BUILT, not connected: the Gregorian figures in
library VERSION 2 (the three cadence kinds, modes 1–8, the cadence index's
last-3 lists by corpus count); `Profile/ClosingFigures.cs`; the slider
`WordKindKnobs.UserCellProbability` (0 = Gregorian always, the start);
`ProfileWordGenerator.GenerateCadence` (count, figure, then the held word
before it) and `HeldWordFill`'s fixed ending. CHOICES MADE IN BUILDING (w)–
(cc) are in the amendment. MEASURED after (the ending probe re-run, output
`zz-profileending2.txt`): distance 0.04–0.16 in every mode of 30+ corpus
words, under the split-half floor (0.14–0.29); before, 0.25–0.52. And
choice (o) measured (`Tests/Zylafaun.Tests/obj/ZzChainProbe.kept.txt`,
output `zz-chain.txt`): the real chants' sequences of word kinds, 600
melodies, each word made from the last generated note — 0 of 7,482 words
could not be made; the generator test's 23 of 2,400 come from its random
previous notes, in rows the chains do not reach (Cauda, the chained
melisma, the gradual-verse close) or in thin Tenor rows.

**P3-5 (put 2026-11-02): HOW IS THE PROFILE CONNECTED TO THE GENERATOR?**
What is ready: every word with a profile row can be made (shape, first and
last notes, fill; the cadence words figure first); the row by kind and
place; the note count drawn. Alternatives: (a) REPLACE — every word with a
row is made by the profile from the next build on; the walker stays only
for the six studio kinds with no row (Flexa, Preparatio, Inventio,
Transitus, Cadential Extension, Terminal Melisma Appendage) and for a word
the profile cannot make; every seed gives a different piece from then on,
and an old recipe regenerates as a new piece (its saved notes are kept);
(b) A CHOICE ON THE SUITE, KEPT IN THE RECIPE — "words made by: the walker
/ the profile"; new suites start on the profile; a recipe saved before
records the walker and regenerates as it was; the walker is kept until he
retires it; (c) ONE KIND AT A TIME — the body words first, then the
recitation, the openings, the cadences, each auditioned before the next,
under (b)'s choice. Recommended: (b) — he can hear the two side by side
on the same seed, and nothing saved changes. Costs named: two word makers
kept until the walker is retired; for a profile-made word the walker's
other layers do not act (the corpus initium figures, the medial-landing
snap, the gesture gate, the formula memory, the recitation forcing, the
built-in cells), which is the profile's purpose but is named here as
each of them going silent. LIMITATIONS: the rhythm, the cadence region
across words, the phrase types' entry and exit windows (ISS-044) and the
dials' names are not part of this step; what the generator does with a
word the profile cannot make is the walker's fallback under (a) and (b),
measured at 0 of 7,482 over the real chants' sequences.

**His questions on choices (y) and (z), 2026-11-02, before P3-5 is
answered.** (1) "Explain: The built-in ones are not used here." — the
built-in cells are the two hand-entered cells per mode the program ships
(`BuiltInFunctionalCellSets`, provenance "system", e.g. mode 1 Mediatio
(4,3,4) and (3,4), every mode's Phrase Final (2,1,0) and (1,0)); the slider
chooses between the real chants' figures and HIS cells, and the built-in
cells are neither; D393's second clarification PROPOSED (not ruled) that
they retire on the Gregorian side once the corpus figures exist, and
choice (y) put that proposal into effect on the new path; their notes are
already among the Gregorian figures, at the corpus's weights; his own file
holds three sets — copies of the built-in mode 1 Mediatio and Phrase Final
sets and the mode 5 Phrase Final set, with his added cells (3,5,4),
(1,−1,0), (2,1,0,1,0), (1,0,−1,0) — and the slider uses all of those,
the copied built-in cells inside them included; the old walker still plays
the built-in cells until the connection. (2) "That seems very wrong. Why
would you allow tritones? What is the rationale for that?" — the rationale
given in building: a stored figure is either a measured fact of the chants
or a cell he wrote on purpose (D393, the playground), so the walker's rules
were not to refuse it. It CONTRADICTS the eightieth amendment, which made
the tritone bans HARD, and it was wrong to make it a building choice.
MEASURED (throwaway probe, source kept local as
`Tests/Zylafaun.Tests/obj/ZzFigureRulesProbe.kept.txt`, output
`zz-figurerules.txt`): 0 of the 213 Gregorian figures, 0 of his 10 cells on
file and 0 of the 34 built-in cells hold a neighbour tritone, a move wider
than a fifth or a framed tritone; 0 of 24,000 generated cadence words hold
one (seam included). So the exemption has never acted, and removing it
changes no word made today. Put to him: (a) the hard rules act inside the
figure too — a figure, his or the chants', that breaks one is never drawn
for that word — recommended, the eightieth amendment kept as ruled; (b) as
(a), with a dial, off at start, that lets HIS cells break them on purpose
(the seventy-eighth amendment's creative-violation caveat) — an amendment
to the eightieth.

ANSWERED 2026-11-02, "1b" — (a): D294 ninety-fourth amendment; choice (z)
withdrawn. BUILT: `HeldWordFill.BreaksNeighbourRule`, a held ending that
breaks it refused, a figure that breaks it never drawn, the framed tritone
checked on a word that is its figure whole; test
`AFigureThatBreaksAHardRule_IsNeverDrawn`. Choice (y), the built-in cells,
stands as explained unless he says otherwise. NEXT: P3-5.

P3-5 ANSWERED 2026-11-02, "2c. The Walker seems more amenable to playground
purposes, so I wouldn't want to consider removing it entirely." — (b), the
choice on the suite kept in the recipe, with the walker kept for good: D294
ninety-fifth amendment. BUILT AND CONNECTED: `ChantWordMaker`,
`ChantSuiteNode.WordMaker` (the studio's suite starts on the profile, a
suite built in code on the walker), the recipe's `WordMaker` (null = the
walker), `ProfileWordSource`, and the engine making a word from the profile
first; tests `ProfileConnectionTests`. CHOICES (dd)–(ii) in the amendment.
MEASURED on default trees (probe source kept local as
`Tests/Zylafaun.Tests/obj/ZzConnectedProbe.kept.txt`, output
`zz-connected.txt`): profile words at the profile's note counts on the first
run and after the write-back alike; 6 of 288 Caudas in mode 3 left to the
walker; the walker-suite tests unchanged. A fault found and fixed in
building: a Preparatio the studio turns into a Mediatio (FUNC-PREP-02) had
its request built from its old kind and went to the walker; the request is
now asked with the kind the word has when it is made (choice (ee)).

**P3-6 (put 2026-11-02): WHERE DOES THE WORD MAKER'S CONTROL GO?** Nothing on
screen sets the suite's word maker, so one piece cannot be switched between
the walker and the profile, and a studio suite that opened an older melody
stays on the walker for the rest of the run. To be placed with him (D124):
the question, its alternatives and their costs are put in the reply.

P3-6 ANSWERED 2026-11-02 by his own order after looking at the studio:
"Mode and mode-framework, top lane: insert a toggle between the mode and
the rhythm controls that toggles between Profile and Walker." — D294
ninety-sixth amendment. BUILT: `WordMakerToggle` (Profile top edge lit,
Walker bottom edge lit), help card, help page, test
`WordMakerToggleUiTests`; Reset/Clear sets the studio's suite back to
Profile (choice (jj)).

## LIMITATIONS (stated up front, per his 2026-08-07 order)

1c. The guarantee is DISTRIBUTIONAL: generated words fit the measured
    statistics in aggregate (verified by the validation report). No profile
    can guarantee that one particular drawn word sounds idiomatic; individual
    draws can still be odd.
2c. The measured population inherits the D232 designer segmentation: the
    syllable tokenizer's rules, and the fact that the melismatic mass genres
    are written in the corpus as one giant word while Kyrie/Sanctus/Agnus/
    Gloria exist only as ~10-note incipit stubs — those genres contribute no
    word rows. The rows describe the measurable subset, not the whole
    repertoire.
3c. Thin scopes are real: mode 6 has 15 melodies; per-kind × per-mode cells
    will be thinner still. Where fallback governs, mode character flattens
    toward the global row.
4c. Pitch only. Volpiano carries no rhythm, so word morphology describes
    degree sequences; durations stay with the existing rhythm machinery.
5c. Every seed's output changes wholesale when Phase 3 lands (the accepted
    consequence of the D288 direction), and assets saved before it regenerate
    differently.
6c. Calibration fits knob defaults to targets; it cannot make the walker
    express what its grammar forbids. Conflicts between a profile obligation
    and the grammar surface in the validation report for his ruling.
7c. Classifying corpus morphemes into generator kinds (1b(i)) is inferred, so the
    rows carry classification noise; the report states each row's sample size
    and the classification rule so the noise is inspectable.
8c. The descriptions vary in specificity across word kinds: psalm-tone and
    cadential functions are described in detail; Body/Inflection/Appendage
    kinds thinly. The Phase-0 digest will show the unevenness plainly, and
    thin descriptions leave more of those kinds' form to measured numbers.
9c. Description and measurement can disagree (a described norm the corpus
    does not bear out, or corpus behavior no source describes). Neither wins
    silently: each conflict is surfaced in the Phase-1 report for his ruling.

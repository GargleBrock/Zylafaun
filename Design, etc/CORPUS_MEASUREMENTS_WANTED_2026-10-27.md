# Corpus measurements the counterpoint thread needs (2026-10-27)

Written for the PALESTRINA thread (`Branches\Zylafaun-palestrina`, `wip/palestrina-statistics`),
at his word: the counterpoint thread's baseline is being corrected to conform to
Palestrina's numbers (ruling C95), and these are the numbers it does not yet have. The
engine-side measurements that raised each one are in
`Design, etc\WRITING_THE_VOICES_TOGETHER_PLAN.md` §3.3–§3.5 (the counterpoint tree).

**Conventions, the same as the existing extrema battery** (`PalestrinaAnalysis\Analyses.cs`
`ExtremaAnalyzer`, `Program.cs` §4): report by VOICE POSITION within the movement —
outer-top, internal, outer-bottom (ISS-162: never by rank); a phrase is a run of notes with
no rest of a semiminim or longer inside it (`Positional.PhraseGap`), phrases of ≥ 4 notes
unless said otherwise; a position within a phrase is the onset's share of ELAPSED TIME,
first onset to last onset; pitches in semitones; distributions as decile rows plus a median
and n, the way §4 prints them; add the rows to `PALESTRINA_ANALYSIS.md` and the new CSVs to
`Results`, and copy the headline numbers into `PALESTRINA_CORPUS_HEURISTICS.md` §3.3–§3.5
with the date.

## A. Needed now (the corrections in hand)

**A1. Each voice position's compass relative to the TENOR's** — the register rule.
For each movement with a tenor (the cantus-bearing voice; where no voice is so named, the
voice whose position is internal and nearest the bottom, and say how many movements that
fallback covers): for each other position, its lowest and highest note MINUS the tenor's
lowest and highest (four numbers per voice: low − tenor low, high − tenor high, and the
80%-band's edges likewise); medians, deciles, n. Also the same relative to the MODE'S FINAL
(low − final, high − final), by mode. **Grounds:** the engine's window for a voice above
the chant is today the chant's compass plus 7 semitones per stack (`MultiVoiceComposer.
FloridSideAnchoredWindow`, C22's reach), which puts the soprano's ceilings at C6–G6 where
the corpus's top voice never passes A5; the replacement is the corpus's own spacing.

**A2. The phrase PEAK above the phrase's FINAL note**, in semitones, per position: the
distribution (0 / 1–2 / 3–4 / 5–7 / 8+ and the median), and separately for phrases whose
final is a cadence (the §cadence battery's arrivals) and phrases whose final is not.
**Grounds:** the planner now sets a voice's peak "at least a step above any pinned tone
after the peak window" (+2 + a 2-semitone tolerance) — a construction awaiting this row.

**A3. Where the phrase's FINAL sits in the voice's range**: the final's semitones below the
voice's movement ceiling, and its share of the movement compass ((final − low) / (high −
low)), per position; separately for cadence finals. **Grounds:** the cadence planner closes
the top voice on the chant's cadence tone an octave up, always (`CadencePlanning.
PlanCantizans`, close = t + 12), and the measurement found the lone soprano's close AT its
ceiling in 55% of the phrases that peak on it; the row says where Palestrina's top voice
closes within its range.

**A4. The cadence CLOSE INTERVAL by voice position**: at each cadence arrival, what each
position closes on relative to the final — the final's octave, the fifth, the third, the
final itself — as shares per position. (The heuristics have the cantizans above/below the
tenorizans at 61%/21%; this is the per-position table.) **Grounds:** the same close rule
as A3 — whether the top voice always carries the octave close.

## B. Needed for the next corrections (the bass, the movement level)

**B1. The outer-bottom's SUCCESSIVE PHRASE MINIMA** — the mirror of §4's "Successive
outer-top phrase maxima": next phrase's minimum higher / same / lower, the median move,
and the position of the LOWEST phrase within the movement's phrase sequence (deciles,
median). **Grounds:** the bass's movement-level floor goal (C94 fourth amendment: the
bass's trough is its goal); the probe prints these for the engine against "not measured".

**B2. The movement CEILING and FLOOR relative to the final**, per position and by mode:
ceiling − final, floor − final (semitones), medians and deciles. **Grounds:** the
movement-level goal (design document §7.7): the soprano's ceiling pitch drawn first, the
phrase goals within it.

**B3. The contour CONDITIONED on the extremum** — for the rule "extrema shape the contour"
(C94 fourth amendment): per position, a joint table of the peak's decile (its place in the
phrase) against the contour class (arch / rises / falls / level, as the line battery
classifies them), and against the first move's direction, and the final-approach class
(step / repeat / leap) against the peak's height above the final (A2's bins). **Grounds:**
the planner derives the class, the first move and the final approach from the drawn
extremum; today it would have to guess the derivation.

**B4. Which voice sings the TEXTURE's highest note**: per movement, the position of the
voice holding the texture's ceiling (and floor), and at each phrase's texture peak likewise
— shares per position. (The tenure plan has rank 0 holding the top 76% of sounding time;
this is the extremum's owner, not the time share.) **Grounds:** his factor that with voice
crossing the extremum belongs to the texture's edge, not a slot (§7.7).

## C. Already owed, unchanged

**C1. Paired passages by voice pair** (design document §7.0): which pairs move in parallel
imperfect consonances, how often and how long (the §8.2 chain lengths by PAIR), and whether
in the same rhythm. **C2. Soprano–bass CONTRARY motion by phrase**: the share of the outer
pair's both-moved transitions that are contrary, per phrase and per movement (the C94 third
amendment names contrary motion the commoner relational goal; the planner needs its rate).

## What the counterpoint thread does with them

A1 → the window rule; A2–A4 → the pin floor and the cadence close; B1–B2 → the bass's and
the movement-level goals; B3 → the derived contour; B4 → the texture-edge goal; C1–C2 →
the relational goals. Nothing is wired until the numbers exist (C92 first amendment: the
corpus supplies the centers).

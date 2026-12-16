# Plan: the texture planner and the triad layer

**Status: PLAN. Nothing in it is built. His answers to the questions of §9 come before any build.**
Written 2026-11-25 under ruling C156 (2): his words "Then Plan the missing code: the texture planner and
the triad layer. These are large pieces of work." Branch `wip/counterpoint-agent-studio`.

Sources: two read-only surveys of this tree made the same day (kept in the session's scratchpad, not in
the repository; every figure below names its document), the August plan
`PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md` (its phases 3 and 4), `SEAM_TEXTURE_PLAN.md`,
`PALESTRINA_CORPUS_HEURISTICS.md` (the enlarged corpus, 1,319 movements, in original note values),
`HARMONIC_FLOW_OURS_AGAINST_PALESTRINA.md` (our pieces against his, by the Harmonic Flow window's
measure), and the rulings named where they bear.

Every table of figures gives each figure's deviation from his value.

---

## 1. What the two pieces are, and why they were never built

In August (ruling C25, his of 2026-08-06) every measured Palestrina figure was given a home in the style
at once, including figures for code that did not yet exist. Two pieces of that code were named and
never built:

- **The texture planner** (the August plan's phase 3): which voices sound and which rest, when the
  texture is full and when reduced, chordal blocks, the thin opening and the fuller texture toward a
  close. Its figures: the six values of the Texture profile.
- **The triad layer** (phase 4, called there the "sonority-preference layer"): complete triads, root
  position, which member is doubled, how the root moves from one sonority to the next, and a
  dissonance resolving onto a triad. Its figures: five values of the Sonority profile.

The work went instead to the four-voice search, the cadence and imitation planners, the last close, and
the fitting. Some of the texture planner's work was built in that time under other names (§2). Nothing
reads the eleven figures.

## 2. What is already done, and what is not

### 2.1 Texture

| Duty | Built? | Where |
|---|---|---|
| A voice carries its close tone across the join between phrases (bridges) | Yes | the seam planner |
| One voice rests at a join, rotating from join to join | Yes, one voice at most, for 3 given notes | the seam planner |
| A voice waiting for its imitative entry sings, and rests just before it | Yes | C107, C108 |
| Phrases overlap (elision) | Yes, at 72% | the form planner (C72) |
| Voices outside a cadence sing through it | Under "By length pitch together" yes; under the first technique only as a test switch | C133 |
| Evasion of a prepared cadence, four kinds | Yes, at the style's rate (C156) | the seam planner |
| Reduced sections inside a phrase (one or more voices resting for bars) | **No** | |
| Two or more voices resting together | **No** (his music: 7.6% of time) | |
| Who rests most (bottom and tenor most, the alto least) | **No**: the seam planner weighs the alto like the bass | |
| Chordal blocks (all voices on complete triads, at least a breve) | **No** | |
| The thin opening; more complete triads toward a close | **No** | |
| A crossing policy between free voices | **No** (only crossing the chant is priced, C120) | |
| The evasion in which the lower voice leaps (23.1% of his evasions) | **No** | |

### 2.2 Triads, by the Harmonic Flow measure (our pieces against his, four authentic modes)

| Figure | His | Ours | Deviation | Done by |
|---|---|---|---|---|
| Complete triads, share of root events | 50.1% | 49.3% | −1.6% | nothing aims at it; it comes out of the rules |
| Root in the lowest voice | 68.5% | 70.4% | +2.8% | partly C144 (the price on a third in the lowest voice) |
| Third in the lowest voice | 20.7% | 22.3% | +7.7% | C144 |
| Root moves by a fifth or fourth | 32.2% | 25.6% | **−20.5%** | nothing in production (a test switch, "trial 4") |
| Root moves by a third | 18.6% | 30.3% | **+62.9%** | nothing |
| Root stays | 23.8% | 19.9% | **−16.4%** | nothing |
| Bare third or sixth | 24.2% | 28.9% | **+19.4%** | nothing |
| Diminished triads | 2.8% | 0.3% | −89% | held back by D108.3 until its design |
| Major third in the last sonority | 79% | 79% | 0% | C143, C146, C147, C150 |
| Which member is doubled | root 72.8%, fifth 30.1%, third 24.4% | **never measured** | | nothing |
| A dissonance resolves onto a complete triad | 83.1% | **never measured** | | nothing |

So the triad layer's best-known gap is how the root moves, not whether triads are complete.

**CORRECTED by §3's measurement (2026-11-25, `TEXTURE_AND_TRIAD_MEASUREMENT_2026-11-25.md`).** By the
corpus's own construction (sounding time), the construction of the style's figures, our pieces fall
short in every mode and by both techniques: complete triads 10 to 16% below his (first technique), bare
fifths and fourths three times his, the third doubled twice as often, the root moves by fifth or fourth
half as often, a dissonance going on to a triad a third less often, chordal blocks about half his or
fewer, no rise of triads toward the end; under the first technique all voices begin together and rest
together, with no reduced sections. The table above is the Harmonic Flow construction and is kept as
history.

### 2.3 The figures in the style are the old sample's

The eleven values, and the evasion rate C156 connected, hold the old 37-movement sample's figures. The
enlarged corpus gives other values. Deviation of the value in the style from the enlarged corpus:

| Value | In the style (old sample) | Enlarged corpus | Deviation |
|---|---|---|---|
| Strict block time share | 0.256 | 0.255 | +0.4% |
| Tolerant block time share | 0.50 | 0.466 | +7.3% |
| Block median (crotchets) | 11 | 11 (about 7 blocks a movement, not 13) | 0% |
| Full ensemble time share | 0.729 | 0.808 | −9.8% |
| Subset rotation share | 0.73 | 0.838 | −12.9% |
| Opening first triad (crotchets) | 24 | 16 | +50% |
| Evasion rate | 0.58 | 0.63 | −7.9% |
| Triad time share | 0.608 | 0.582 | +4.5% |
| Root position share | 0.793 | 0.772 | +2.7% |
| Root doubled share | 0.743 | 0.728 | +2.1% |
| Root move by fifth or fourth (slices) | 0.528 | 0.488 | +8.2% |
| Dissonance resolves to a triad | 0.851 | 0.831 | +2.4% |

The seam planner's own rest rate (0.27), rotation (0.73) and evasion kinds (195 / 171 / 92 / 60) are
old-sample derivations too.

**REFITTED 2026-11-25 (C156 second amendment, his "yes, refit them in one step").** The style now holds
the right-hand column of the table above; the seam planner holds rest rate 0.192 (1 − 0.808), rotation
0.838 and the evasion kinds' corpus counts 5,125 / 3,867 / 2,442 / 1,168. The table is kept as the
record of what stood before.

### 2.4 Two measures that must not be confused

- **"Full ensemble."** The 0.808 counts a voice as present if it sounds within one bar either side. By
  the moment-by-moment count (C107), all four voices sound at once 49% of the time in his four-voice
  movements; ours 78% after C108. A target must say which it means.
- **"Root moves."** Four constructions give four figures for the share by fifth or fourth: 48.8 (time
  slices), 46.1 (runs, ornaments removed), 38.6 (the strong-rooted skeleton), 32.2 (the Harmonic Flow
  root trace). The same holds for triad share: 58.2% of sounding time against 50.1% of root events. Ours
  and his must be measured by one piece of code.

## 3. The first step for both: measure our pieces with his instruments

**Before either is built**, measure our pieces in all eight modes (C152) with the same code that
measured his music:

- `SonorityAnalyzer` (`Tools\PalestrinaCorpus\PalestrinaAnalysis\Sonorities.cs`, compiled into the
  app): triad share by time, root position, doubling, root moves by slices, dissonance onto a triad. It
  takes a corpus movement, which `HarmonicCogencyService.BuildMovement` already builds from a
  composition.
- The corpus texture measures (full ensemble by both counts, reduced sections and their lengths, who
  rests, rotation, strict and tolerant blocks, the opening's first complete triad, triad share by tenth
  of the movement), from the same analysis code that produced §2.3's enlarged figures.
- The Harmonic Flow probe, extended from four authentic modes to all eight.

The result is one table, figure by figure, his against ours with the deviation, in each mode. It
decides which stages below are needed: a figure already within a tenth of his needs no machinery. This
step changes nothing in the composing.

## 4. The texture planner

### 4.1 What it decides

For each piece, before the search: for every voice, the spans in which it rests (beyond the rests the
imitation and seam plans already give), so that the texture has his full and reduced sections; and,
if §9 question 4 says so, the spans that are chordal blocks.

It replaces the seam planner's one-rest-per-join draw, so that rests are decided in one place; the
seam planner keeps its bridges and evasions.

### 4.2 Where it sits

Inside the composer's attempt loop, after the cadence, imitation, release, sing-through and elided-close
plans (they fix who states a subject when, who closes which cadence, who sings through) and before the
suspension figures (which keep clear of the plans they read). It draws from the attempt's seed by the
same draw the seam planner uses (SplitMix64), so a retry and the later seed increments of C151 plan it
again. Decisions for a whole point (where a block goes, the opening) could be drawn on the form plan,
as the run chains are (C89), on the path where the form planner runs.

### 4.3 How the search is told

- **Rests:** the search already removes a voice's given notes over a planned span
  (`removedGiven` in the four-voice search, fed today by imitation and seam plans). The texture plan
  gets its own channel in the search request, not a ride on the seam plans, because the first relief
  after a dead end drops all seam plans at once. It gets its own relief order and a count of planned
  rests against rests sounded.
- **Chordal blocks:** the search has no "same rhythm as that voice" rule. A block would be written by
  giving every voice the same prescribed figure at each given note of the block (as cadence and
  imitation plans prescribe figures today), with the triad layer's completion price raised inside the
  block. Under "By length pitch together" a prescribed bar is not written note by note, so its fitted
  values do not act there.

### 4.4 Stages

| Stage | What | Gate |
|---|---|---|
| T0 | §3's measurement | none; it decides T1 to T4 |
| T1 | Rests and reduced sections: who rests (bottom and tenor most, alto least), how long (his rest lengths, C138), rotation, two voices together; both writing techniques | the share of time four, three, two, one and no voices sound, each within a tenth of Palestrina's in all eight modes (C156 third amendment); the within-a-bar figures as the check; no fewer pieces finish than now |
| T2 | The thin opening and the fuller texture toward a close | the opening's first complete triad and triad share by tenth within a tenth |
| T3 | Chordal blocks, only if §9 question 4 wants them | block share, block length, blocks per movement within a tenth |
| T4 | A crossing policy between free voices, measured before it is ruled (C55) | crossing figures within a tenth |

**Under "By length pitch together"** the seam rests (0.9 and 6 given notes), resting until the entry,
and the sing-through share were fitted in all eight modes to reach his resting share (C138, C154). T1
would take over that work, so those values would be fitted again in all eight modes (C152).

### 4.5 How stage T1 closes the moment-by-moment table (added 2026-11-25, at his question)

Share of time, all modes (Palestrina's four-voice movements / the program, first technique / second
technique): four voices 49.2 / 74.1 / 59.2; three 37.6 / 11.1 / 18.4; two 11.4 / 4.3 / 21.5; one 1.8 /
2.7 / 0.9; none 0.1 / 7.8 / 0.0. Only one of the ten cells of the program's is within a tenth of
Palestrina's (none sounding, second technique).

Both techniques rest a line about as much as Palestrina does (15 to 16% of a line's time against his
16.5%). What differs is WHEN the voices rest against one another:

- **First technique:** the voices rest all together (the breath between phrases: no voice sounding 7.8%
  of the time) and sing all together (four sounding 74%). T1 takes rest time out of the shared breath
  (every voice but the planned rester carries across the join) and gives it to ONE voice at a time
  inside the phrases, in turn. That lowers "none" and "four" and raises "three".
- **Second technique:** the voices rest alone more often, but too often two at once (two sounding 21.5%
  against 11.4%; three sounding 18.4% against 37.6%). The likely cause, not yet traced: its voices
  rest until their entry at each point's opening, and a voice rests at nine joins in ten for six given
  notes, so two voices are often out together. T1 staggers them: at most one voice out for most of the
  rest time, two together only for Palestrina's share.

The planner draws, for each voice, the spans where it rests, so that the five shares come out at
Palestrina's for the mode; the gate is the table, in every mode. HOW the spans are drawn (from his rest
lengths and his counts of who rests, laid on the bar's start and middle) is T1's own design, to be put
to him before T1 is built.

## 5. The triad layer

### 5.1 What it would be

Preferences (C148: graded values that rank the choices the grammar leaves open) added to the price of a
candidate note in the four-voice search, each a value of the style's Sonority profile, fitted to his
figure in every mode:

1. **Root moves:** the price "trial 4" built as a test switch (by kind of move, one table for all modes,
   as every corpus source advises), made a style value. Trial 4 in Dorian brought fifth or fourth from
   −20% to −8% and the third from +63% to +35%, at a cost of 2 to 3 points of complete triads and 2 to
   4 points of third in the lowest voice. So it must be fitted together with C144's price.
2. **Complete triad**, **root position** (widening C144), **doubling** (root, then fifth, then third),
   **a dissonance resolving onto a triad**: each only if §3's measurement finds it outside a tenth of
   his.

### 5.2 What the order of writing allows

The top voice is written whole first and sees no other voice when the chant is silent. The bottom voice
sees the top voice. The two inner voices are written last, together, and only the one that chooses
second at a moment sees the whole four-voice sonority. So completing a triad and choosing the doubled
member fall to that last choice, and the two compete in it. The pieces that fail to finish already fail
in that inner phase (C150), so every price there is measured for the pieces it costs.

### 5.3 Stages

| Stage | What | Gate |
|---|---|---|
| S0 | §3's measurement (shared with T0) | none |
| S1 | Root moves, fitted together with C144's price | root moves within a tenth in all eight modes; triad share and root in the lowest voice stay within a tenth; no fewer pieces finish |
| S2 | Whichever of completion, root position, doubling, resolution onto a triad S0 finds outside a tenth | that figure within a tenth, the others kept |

The diminished triad (2.8% his, 0.3% ours) stays out until D108.3's design is made; whether a triad
price counts it is §9 question 5.

## 6. How the two meet

A chordal block is a run of complete triads, and the fuller texture toward a close is a rise in
complete triads. The August plan left open whether such things are the search's prices or the
planner's policy (C25 item 6). This plan's answer: **both, in two parts** — the planner decides WHERE
(the spans: a block, the last tenth before a close, the opening), and the search's prices decide HOW,
note by note, with the triad price raised inside the planned spans.

## 7. Risks

- **Pieces failing to finish.** Planned rests, prescribed block rhythms and new prices all narrow the
  inner voices' choices, where pieces already fail. Every stage's gate counts the pieces that finish.
- **Seed increments (C151).** After an increment that draws the plans again, the bars kept from before
  were written under the earlier plan; the texture plan for those bars must be taken from the music
  standing there.
- **Prices fitted without these.** Every fitted price shares the candidate's rank with any new term;
  trial 4 showed the coupling. Figures within a tenth now can be pushed out.
- **The given-note grain.** Rests start and end on given notes (or half of one); his rests begin on the
  bar's start 98.2% of the time and end on its middle 76.7%.
- **Boundaries every voice rests across** are never crossed by the search's backtracking; planned rests
  change which boundaries those are.
- **Measuring.** Sets compared on one build, one saved state of his melody store, and under equal load
  on the machine.
- **Names.** "Root motion" is the term C81's fifth amendment rejected; the value
  `RootMotionFifthClassShare` carries it (§9 question 6). "Homophonic" is his word for a leading voice
  with accompaniment, so a block is a "chordal block", never "homophonic".

## 8. Order of the whole

1. §3, the measurement (T0 = S0).
2. Refit of the old-sample figures, if he so rules (§9 question 2).
3. S1, root moves (the one figure known to be far off).
4. T1, rests and reduced sections.
5. T2 and S2, as the measurement shows them needed.
6. T3, chordal blocks, if wanted; T4, crossing.

## 9. Questions for him (the build waits on them; put one at a time)

1. **Measure first?** Measure our pieces in all eight modes with the code that measured his music (§3)
   before building any stage. *Recommended: yes; it changes nothing in the composing and decides which
   stages are needed.* ANSWERED "yes, measure first" (C156 first amendment); DONE 2026-11-25, see
   `TEXTURE_AND_TRIAD_MEASUREMENT_2026-11-25.md`: every stage of §4 and §5 is needed.
2. **Refit the old-sample figures?** The eleven values and the evasion rate (§2.3), and the seam
   planner's rest rate, rotation and evasion kinds, to the enlarged corpus. In August this was left as
   one decision of his. *Recommended: yes, in one step, before any stage is fitted against them.*
   ANSWERED "yes, refit them in one step" (C156 second amendment); DONE 2026-11-25.
3. **Which "full ensemble"?** The moment-by-moment count (all four sounding: his 49%) or the count
   within a bar either side (80.8%)? *Recommended: the moment-by-moment count as the target (C107 and
   C108 judged by it), the other as a check.* ANSWERED "yes, the moment-by-moment count" (C156 third
   amendment): the target is the share of time four, three, two, one and no voices sound (Palestrina's
   four-voice movements: 49.2 / 37.6 / 11.4 / 1.8 / 0.1%); the count within a bar either side is the
   check. The figures enter the style when stage T1 is built.
4. **Chordal blocks without a text?** In his music blocks are text declamation; the program has no
   text. Place them by what surrounds them in his music (after dissonant passages 67.8%, rarely at a
   cadence 7.7%, about 7 a movement), or leave them out until a text exists?
   ANSWERED (C156 fourth amendment): "remember, this is a playground. Implement experimentally where
   we have to. put it on a switch. So build the blocks, and we'll work with them." BUILT 2026-11-25 as
   an experiment on a switch, off as shipped: the style's Texture profile value "Chordal blocks
   planned"; `Texture\ChordalBlockPlanning.cs` places blocks in the room the other plans leave; in
   the search every voice takes the block's rhythm and a tone that keeps the sonority from being a
   complete triad pays "Block triad price". This is stage T3, built ahead of T1 and T2 at his word.
5. **The diminished triad in a triad price?** Counted as a complete triad, or left out until D108.3's
   design?
   **Put to him 2026-11-25; he asked first: "we need to know what follows those diminished triads.
   How is the tritone handled?"** Measured the same day (`DiminishedTriadFollowProbe`, on the corpus
   tool's own slices and run definition; its 6,417 runs and position shares reproduce the corpus
   report's §16; full tables in `DIMINISHED_TRIAD_FOLLOW_MEASUREMENT_2026-11-25.md`). Palestrina's
   four-voice movements, 2,715 diminished triads, each read as B, D and F:
   - Position: D lowest (first inversion) 82.8%; F lowest 9.6%; B lowest 7.6%.
   - What follows (first consonant sonority within a minim holding a new note): a sonority on C
     63.6% (C major triad 28.7%, C with E 17.9%, C minor triad 5.7%, C with E flat 5.0%, C with F
     4.3%, C with G 2.0%); D minor triad 10.3% (B was a sixth over D, falls to A); A minor triad
     7.3%; F major triad 5.6%. It follows at once, no dissonance between, 78.1%.
   - The B: up a semitone to C 78.5%; down a tone to A 16.2%; stays 2.2%; leaps under 1%.
   - The F: down a semitone to E 38.4%; up a tone to G 26.2%; stays 18.1%; down a tone to E flat 6.8%.
   - Together: B to C with F to E 34.0%; B to C with F to G 23.8%; B to A with F staying 13.1%.
   - The lowest note, D lowest: down a tone to C 73.5%; stays 11.2%; up a tone to E 5.5%.
   - A tritone note lowest (17.2%): median one crotchet; B lowest begins on a strong minim 1.0%,
     and B to C with F to E 73.4%.
   The program today: a diminished triad measures over the tension ceiling (D108), so the search
   refuses it as a standing sonority whatever a triad price says; counting it in the block price
   alone would change nothing. The corpus document's own section (§14 of
   `PALESTRINA_CORPUS_HEURISTICS.md`) is the Palestrina thread's to extend with these figures.
   **His order next, the same evening: "Try this. rule: neither member of the tritone may leave the
   tritone by leap. Neither may they move in parallel. How far off is that rule from his? Build and
   measure that."** Built as an experiment on the style's switch "Diminished triads admitted"
   (`SonorityProfile.DiminishedTriadsAdmitted`, off as shipped) and measured: ruling C156 fifth
   amendment, tables in `TRITONE_RULE_MEASUREMENT_2026-11-25.md`. In short: Palestrina keeps the
   first part (4.8% of the tritones in a diminished triad leave by more than a tone) and breaks the
   second at 24.9%, nearly all of it F below B, both rising onto a fourth (45.6% there; 3.2% where
   B lies below F). Under the rule the program writes 2.02 (first technique) and 3.58 (second)
   diminished triads a piece against his 5.44 and keeps the rule, but its B goes up a semitone in
   only 33% and 17% (his 78.5%). The question as first put (the block triad price) stays open
   behind the next one: whether to bind the B to rise.
   **His "yes, bind the B" (C156 sixth amendment, built and measured the same night):** the root's
   voice next strikes a semitone above or a tone below, and the triad is left only when its root
   moves. The B then stays in 0.4% and 0.3% (his 2.2%) and goes up a semitone in 50.2% and 30.0%,
   but down a tone in 41.7% and 55.3% (his 16.2%); the diminished triads fall to 1.15 and 2.01 a
   piece; the C major triad follows in 4.2% and 2.3% (his 28.7%). With leaving together onto a
   fourth allowed as well (a test, not in the app) the C major triad follows in 12.8% and 5.7%.
   Next question put: shall the rule's second part allow that one motion.
   **His two orders of 2026-11-26 (C156 seventh and eighth amendments):** the trial rule was "strictly
   an experiment", and the defaults take whatever comes closest to Palestrina: the diminished triad
   now ships admitted, fitted (`DIMINISHED_TRIAD_FIT_2026-11-26.md`); and "our defaults must bring
   us to Palestrina's cadential use of the tritone": closes inside the piece with the chant as
   the lowest voice under the leading note and the fourth degree, with the annotation "tritone of
   the cadence" on the two notes (`CADENTIAL_TRITONE_MEASUREMENT_2026-11-26.md`). The block triad
   price still counts only major and minor triads; that part of this question stays open.
6. **A name for the root-move figures.** C81's fifth amendment rejected "root motion"; the Harmonic
   Flow window says "root moves". Rename `RootMotionFifthClassShare` accordingly?
7. **Where and how (C25 item 6).** The planner decides where, the search's prices decide how (§6).
   Confirm or rule otherwise.

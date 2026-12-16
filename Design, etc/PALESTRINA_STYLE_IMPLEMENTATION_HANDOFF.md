# Palestrina style implementation — thread handoff

Written 2026-08-06 to open a dedicated thread for **ISS-093**, the Palestrina / Byrd / Lassus
style triangle, starting from its Palestrina corner. Two build phases are in; this document is
the single place a new session starts.

**Re-quoted 2026-08-16 for the corpus enlargement.** The corpus grew from 37 movements to
1,319 on 2026-08-15, three measurement defects were repaired after it (ISS-162, ISS-163,
ISS-164), and the sonority-vocabulary battery was added as §15. Every count and figure in
this document was meant to be checked against the current heuristics on that date. The build
plan below is unchanged by any of it — the numbers moved, the destinations did not.

**Re-quoted again 2026-10-24, after the ISS-166 independent audit** (ledger row RP-2,
`Tools\PalestrinaCorpus\IndependentAudit\LEDGER.md`). The audit found that §6 and §7 had NOT been
reached by the 2026-08-16 re-quote: they still carried the 37-movement corpus's figures and the
status of 2026-08-06. Both are now current; each figure that changed names the old one beside it
as "37-movement corpus", and the two suspension/passing tensions in §8 item 7 are current too.

**Read this first, then the three documents in §2.** A new thread in a new folder has no
per-machine memory store, so everything load-bearing is repeated here rather than pointed at.

---

## 1. Where the work stands, in one paragraph

A **1,319-movement** Palestrina corpus has been measured exhaustively — surface grammar
(cadence, line, dissonance, rhythm, sonority, texture, voice relations, imitation), position
within the inter-cadence span, the diminished triad, the vertical-sonority vocabulary and its
transitions, and, separately, harmonic tension over time. The first 35 measured constraints
have been mapped to a destination in the counterpoint engine's style machinery; constraints
38–40 (the positional regimes, §13) are measured but not yet mapped, and §15's vocabulary is
input to the unheld ISS-156 design session rather than a constraint list. The user ruled the six gating design questions (**C25**) and two build
phases are committed and awaiting his audition. What remains is Phase 2's second half, then the
texture planner, then the sonority-preference layer — plus two questions he has not yet been
asked to rule (§7).

---

## 2. The documents, in reading order

All under `Design, etc/`.

| document | what it is |
|---|---|
| **`PALESTRINA_CORPUS_HEURISTICS.md`** | The measured surface grammar: **18 sections plus a 40-item** generator-ready constraint list. §1–§11 are the original battery, §12 body saturation, §13 position within the inter-cadence span, §14 the diminished triad, §15 the vertical-sonority vocabulary and its transitions, §16 melodic values (duration patterns and interval by note value), §17 voice crossing in score order, §18 the sonority sequence by dissonance reduction. *(Until 2026-10-24 this read "15 sections", the count before §16–§18 were added on 2026-08-18 and 2026-08-19; ISS-166 audit, ledger row RP-17.)* Every number measured from the corpus, never estimated. **This is the primary source.** |
| **`PALESTRINA_TENSION_HEURISTICS.md`** | Harmonic tension over time, measured with the app's own analyzer. 15 heuristics T1–T15 plus what the measurements say about the engine's present constants. Written 2026-08-06, **rewritten 2026-08-15 on the 1,319-movement corpus** — the earlier figures are superseded. |
| **`PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md`** | The mapping: **constraints 1–35** to a destination (existing dial / new profile block / unbuilt machinery) and a kind (refusal / priced row / seeded draw). Carries the units map, the Phase 1 concrete values, and the six questions C25 answered. Its finding and corpus-ground columns were re-quoted 2026-08-16 and carry **⚠ RETUNE** on the four rows whose ground moved far enough to want re-deciding. **Constraints 38–40 (the positional regimes) are not yet mapped**, and §15's vocabulary is input to the unheld ISS-156 design session rather than a constraint list. **This is the build plan.** |

Background from the 2026-07-04/05 design discussion, still valid but superseded in specifics by
the measurements: `large_scale_phenomena_palestrina_byrd_lassus.md`,
`surface_level_data_palestrina_byrd_lassus.md`, `GENERATIVE_DIRECTION_AND_MOTIF_ALTITUDE.md`.

**The running records:** `ISSUES.md` ISS-093 (the thread's own status block), ISS-135 (what is
unruled), ISS-132 (the texture planner); `RULINGS.md` C25 (the six answers) and D108 (tonight's);
`LOOSE_ENDS.md` §2 row `0b1` (the audition still owed).

---

## 3. Where the data and the tools live

Everything below is **outside the repository**, following the cantus-scraper precedent: analysis
tools are standalone console programs, not part of the app.

- **Corpus — TWO sources since 2026-08-15, neither committed.**
  `Tools\PalestrinaCorpus\Corpus\Palestrina_Kern\` holds **1,318 Humdrum kern movements** and
  `Corpus\Palestrina_Curated_MIDI\` the original **37 MIDI files**; the work-level merge keeps
  **1,319 movements** by dropping the MIDI copy of each of the five contested Masses. Restore
  either with `Corpus\fetch_palestrina_kern.ps1` / `Corpus\download_palestrina_curated.ps1` and
  verify both SHA-256 manifests. **Load through `CorpusLoader.LoadAll`** — merged is the
  default; the raw loader double-counts those five Masses (ISS-163).
- **The kern corpus is in ORIGINAL MENSURAL VALUES** (4/2, the minim a half note), where the
  MIDI transcriptions halved everything. Read heuristics §1.1 before quoting any duration.
- **Surface analyzer:** `Tools\PalestrinaCorpus\PalestrinaAnalysis\` —
  `dotnet run` regenerates `..\Results\PALESTRINA_ANALYSIS.md` and **35 CSVs**, among them
  `notes.csv`, `slices.csv`, `cadences.csv`, `dissonance_events.csv`, `phrases.csv`,
  `phrase_extrema.csv`, `movement_extrema.csv`, `ambitus.csv`, `crossing_rank_episodes.csv`
  (named `crossing_episodes.csv` until 2026-08-19; that name now belongs to the C55
  score-order battery's episode file, beside `crossing_prevalence.csv`,
  `repetition_runs.csv` and `oscillation_runs.csv` — heuristics §17 and §16.10),
  `crossing_pairs.csv`, `triad_runs.csv`, `imitation_entries.csv`, `subset_spans.csv`,
  `gap_histogram.csv`, the seven `positional_*.csv`, `diminished_triads.csv`,
  `body_saturation*.csv`, and the five sonority files (`sonority_census.csv`,
  `sonority_census_by_bass_degree.csv`, `sonority_census_by_station.csv`,
  `sonority_transitions.csv`, `seventh_onsets.csv`). Three more come from PowerShell passes over
  those dumps: `line_battery_by_voice_position.csv`, `subject_census.csv`,
  `subject_head_shapes.csv`.
- **Tension analyzer:** `Tools\PalestrinaCorpus\TensionAnalysis\` —
  `dotnet run` regenerates `..\Results\TENSION_ANALYSIS.md`, `tension_slices.csv`,
  `tension_quarters.csv`. Also `-- probe` (model landmarks and spelling invariance), `-- diag`
  (stored-versus-pristine asset, the live oracle, extremes), `-- triads` (the exhaustive triad
  voicing scan).

**How the tension analyzer reaches the app's model**, since it will need repeating: it targets
`net10.0-windows` with `UseWPF`, links the surface analyzer's `Midi.cs` and `Sonorities.cs` **by
source** so both tools build identical slices, and references
`e:\ZylaphonX\Zylafaun-sketch\bin\Debug\net10.0-windows\Zylafaun.dll` with
`<Private>false</Private>`. At run time an `AssemblyLoadContext.Default.Resolving` hook loads
Zylafaun's dependencies out of that bin folder. **The hook must be installed before the runtime
compiles any method body that mentions a Zylafaun type** — put the work in a separate method
marked `[MethodImpl(MethodImplOptions.NoInlining)]`, or it throws `FileNotFoundException` on
entry. If the thread moves to a new folder, repoint that path at the new tree's bin.

---

## 4. What is ruled, and therefore binding

**C25 (2026-08-06)** — his six answers to the parameterization plan's gating questions:

1. **Baseline R is updated in place** with the measured values. It stays one shared dictionary
   read by both Classical polyphony and Roman school; derived styles inherit where they do not
   override.
2. **A style may own plan-settings defaults** — `StyleSettingsPreset` gains optional
   cadence/imitation/plan defaults; the session drawer seeds from the style and a touched drawer
   wins. Session-only scope ends. *(Phase 2, not yet built.)*
3. **The six profile-block names are approved**: `CadenceProfile`, `MelodicProfile`,
   `RhythmProfile`, `SonorityProfile`, `TextureProfile`, `ImitationProfile`.
4. **Roman school realizes florid** — added to `StyleFloridShapeChooser.ByStyle` at the same
   corpus-fitted table as Classical polyphony.
5. **The weak-minim struck-dissonance rule is a priced row near the top of the scale**, not a
   refusal. The corpus cell is 7% — near-empty but not zero, and the playground rule holds that
   everything is a dial.
6. **The sonority-preference layer proceeds.** Whether it lands as engine pricing or as
   texture-planner policy was deliberately left open; that choice is put to him when Phase 4 is
   reached.

**D108 (2026-08-06)** — from the tension measurement:

1. `SonorityTensionOracle.LimitFor` is removed. Under the D49 stacked-over-lowest reading a
   consonant triad measures its inversion's value at any tone count, so a per-count ceiling could
   never differ from the flat one.
2. **`HarmonicIdiomContext` is the mechanism** by which a style admits a sonority the flat ceiling
   refuses — not a style-supplied numeric ceiling.
3. **Nothing about diminished triads is built until their handling in the corpus is fully
   measured.** His words: "for them to be musical the context of use of these diminished chords
   is crucially important, so we just don't stick them in without a full understanding of how they
   are handled in the corpus."

**Standing constraints from earlier rulings that this work must not violate:**

- **D48** — inversion legitimately changes a sonority's tension; **spacing must not**. This is why
  every major or minor triad voicing measures one of exactly six values.
- **D50.1** — the stable ceiling is a *definition* (the most tense close-position consonant triad,
  any inversion), currently 11.5. The number moves only if the analyzer's tables are retuned.
- **C9-16 amendment (2026-08-02)** — the span-level numeric tension budget is removed and is not
  to be reintroduced. Per-phrase summed-tension **reporting** was never the budget and remains.
- **ISS-037** — seed-to-output determinism. Any per-event probability draw must come from the seed
  tree (kind K3 in the plan), never from an ambient random source.
- **The playground reframe (2026-07-05)** — a corpus quantity may be *set* freely, but never
  *mislabeled*. Annotate every value `[CORPUS]` (measured directly) or `[DESIGNER-FROM-CORPUS]`
  (the rate is measured, the cost or scale is a construction). His ear rules on the fits.
- **The genre floor (2026-07-04)** — the corpus is Latin sacred polyphony. Nothing here licenses
  importing Byrd or Lassus genre features into the Palestrina corner.

---

## 5. What is built, and its audition state

Both phases are on the trunk as of the sixteenth full merge (`c4efb59`).

**Phase 1 — `f206d19`.** Baseline R retuned in place (leap-recovery 90→80, cambiata 25→60,
anticipation 40→85, cross-relation 70→85), with `[CORPUS]` / `[DESIGNER-FROM-CORPUS]` annotations
throughout; the florid shape table refitted to the measured note mix (SingleNote 10→45, TwoNotes
40→30, FourNotes 25→10, SuspensionAttack 25→15); Roman school added to the florid gate;
plan-settings provenance re-annotated.

**Phase 2a — `7da4117`.** `StyleProfiles.cs` carrying the six approved profile blocks as optional
fields on `StyleSettingsPreset`, shared instances on the two Palestrina-family presets; the
weak-minim `weak-beat-struck-dissonance` priced row (Baseline R 90, base 0.5 — below the
categorical-violation class, so never a flat refusal); bass melodic channels plumbed through
`Compose` → request → `CandidateContext` (bass fourth 0.1 / fifth 0.12 / octave 0.3 leap costs,
ornament licenses ×3, non-bass descending octave 0.55) and `RhythmProfile.BassSyncopeScale` 0.6
scaling the deepest below voice's suspension-attack draw.

**A metric finding from Phase 2a worth carrying forward:** the four-crotchet shape's third attack
is grid-*strong* at the crotchet level but sits on the *weak minim*. The binary `IsStrongPosition`
could not express the corpus's three-way grid, so the weak-minim predicate is written over
`SubdivisionCount` / `SubdivisionIndex` instead. Any further metric rule will meet the same wall.

**AWAITING HIS AUDITION** — `LOOSE_ENDS.md` §2 row `0b1`. In the Counterpoint Agent Studio, pick
**Classical polyphony** with Style approximation and compose a chant-cantus agent at a familiar
seed: the surface should move noticeably more in halves and wholes, and with a below voice the
bass should leap more and ornament less than the upper voices. Then pick **Roman school**: it
should produce florid output at all, where before it silently realized 1:1. His ear rules; do not
tune these values further before he has heard them.

---

## 6. What comes next, in order

**Phase 2 remainder** — each is one profile-block field plus one consumer read plus tests:

All durations below are in original note values (§8 item 1): they cross to the engine unchanged.

- Cadence seeded draws in `CadencePlanner`: resolution ornament **~13%** (the lower-neighbour
  pair and its variants; heuristics §2.4 — 37-movement corpus 12%), bass approach mix **59.3%
  bassizans / 20.3% step-up-to-the-sixth-degree / 9.7% enters from rest** (§2.5 — 37-movement
  corpus 63 / 16 / 11). These are bass approaches within COMPLETED cadences, not an evasion mix
  (§10 item 4).
- Imitation seeded draws in `ImitationPlanner`: entry-lag weights on the **semibreve grid
  (median 12 quarters**; 4, 8, 12, 16, 20, 24 — §9; 37-movement corpus "even minim grid, median
  7", the same music in halved units), entry-interval mix **octave 37.3% / fourth 24.7% / fifth
  23.7%** (37-movement corpus 40 / 25 / 21), an imitative-share dial (**60.6%** of entries at the
  eight-bar window — 37-movement corpus 59%).
- C25.2 style-owned plan defaults under the session's existing Touched-override discipline.
- The dissonant-vertical duration charge (constraint 15: **77.0% of dissonant verticals last a
  quarter or less and none exceeds four quarters** — §4; the 37-movement corpus read "none longer
  than one quarter" in halved units). **Deliberately deferred** — it needs the C23 spanned-column
  machinery. Do not rush it.

**Phase 3 — the texture planner (ISS-132(b)).** Its requirements are now numeric rather than
descriptive (heuristics §7, §8.3, §10 items 26–34): the two-state machine (chordal blocks of at
least a breve **25.5%** of sounding time strictly, **46.6%** tolerantly, median **11 quarters**,
**~7 per movement**, **one chord per ~2.86 quarters** with changes on the **strong minim 61.5%**
— 37-movement corpus 25.6% / ~50% / median 5.5 quarters / ~13 per movement / one chord per 1–2
quarters / strong quarters 63%), the switch property (median per block: attack simultaneity
**+0.50** voices per event going in, attack density **−0.50** events, exact restore after — no
ramp either way), block placement bordering dissonant tissue rather than cadences (**7.7%** end at
a suspension cadence — 37-movement corpus 9%), and voice-subset sectioning: full ensemble
**80.8%** of the time, a rotating resting subset (**83.8%** — 37-movement corpus 73%), reduced
sections a median of **two and a half bars**. It consumes `TextureProfile`.

**Phase 4 — the sonority-preference layer** (constraints 21–25: triad share, root-position ratio,
doubling priority, root-motion prior). C25.6 approved that it proceeds; **the mechanism choice —
engine pricing versus texture-planner policy — is put to him when the phase is reached**, not
decided by a session.

---

## 7. What is blocked, and on what

**ISS-135, question (a): is the stable ceiling a refusal or a price? RULED 2026-08-06 (D109) and
built — a refusal gated by metric position.** (Until 2026-10-24 this section still said "UNRULED,
and he has not yet been asked"; ISSUES.md's ISS-135 card holds the ruling.) The corpus figures
behind it, current (tension heuristics §2.3, §2.7): the corpus spends **19.5% of its sounding time
above 11.5**, in excursions of median **one crotchet** (**92.5% last one minim or less**; longest
in the whole corpus, **five minims**; **28.3 excursions per 100 minims**). The *definition* is
confirmed — **96.2%** of complete-triad time falls at or below 11.5. The gate's evidence: off the
minim (on the crotchet) the corpus is above the ceiling **68.9%** of the time, on the weak minim
only **7.1%**. (37-movement corpus, in halved units: median half a quarter, 92.7%, longest four
quarters, 28.3 per 100 quarters, 96.6%, 58.4% and 7.9% — the figures D109 was ruled on.)

**ISS-135, question (b): the diminished triad. MEASURED 2026-08-14 (corpus heuristics §14); the
admission design is open.** D108.3 blocked the design until the measurement it named was made; it
was made by the corpus analyzer, not the tension analyzer as this section once guessed. What is
known: diminished triads occupy **3.8%** of complete-triad time and **about 90%** of that is
first inversion (90.3% of run time, §14.1 — the run/slice reading is an open audit question,
ledger row DR-8; 37-movement corpus 3.2% and 87%) — the one position where the tritone sounds
between two upper voices rather than against the lowest. Every complete-triad slice in the corpus
that exceeds the ceiling is diminished or augmented; no major or minor triad ever does.

**What §14 answers**, item by item against D108.3's list: position; scale degree relative to the
final; metric placement and duration; whether the tritone sounds against the lowest voice as
voiced; which member is doubled; how each tritone tone is approached and left; what precedes and
follows; struck or arrived at; cadence proximity. §14.6 states the joint condition the corpus
admits it under. Read §14 before designing the idiom context.

**What `HarmonicIdiomContext` can say today:** version 1 carries one flat twelve-class consonance
classification and gates the two-pitch-class dissonant-dyad floor. It has no bass-relative form
and no per-sonority statement, so it cannot yet express "the tritone is a dissonance only against
the lowest voice" — which is both the rule the corpus's own dissonance definition uses and what
the 90% first-inversion figure points at. Extending it is part of (b), now that the measurement
is in.

---

## 8. Facts that cost a session a day if rediscovered

1. **Units — REVERSED by the 2026-08-15 corpus enlargement (heuristics §1.1).** The rewritten
   heuristics documents are in original mensural values, which is the engine's own convention:
   **durations cross to the engine UNCHANGED — do not double them.** The old rule (engine =
   2 × corpus, because the 37-movement transcriptions wrote the minim as a quarter) applies
   ONLY to the old documents (git history, 5dd4ab9 and before) and to auditing values baked in
   before the enlargement. The parameterization plan's §2 carries both mappings.
2. **`FloridProfile`'s climax band is 0.55–0.75. The corpus peak is at 0.28.** That band is
   correct for its medieval users; never reuse it for Palestrina.
3. **Baseline R is shared by reference** between Classical polyphony and Roman school. Editing it
   moves both, and moves every derived style that does not override the row. That is what C25.1
   ruled, so it is intended — but know it before editing.
4. **Tension is invariant to the spelling key.** Verified over 403 real corpus aggregations in
   three keys: one disagreement, a two-voice major second reading 18.4 against 18.6 where the root
   selection flips. The corpus's per-file performing transpositions therefore do not disturb any
   tension figure.
5. **The stored "Default" analyzer asset is identical to the pristine `CreateDefault()`** — every
   field equal, and 0 differences over 1,557 corpus aggregations. Either may be used.
6. **Tension landmarks:** octave and unison 0.00, fifth 1.00, major third 3.40; major triad
   8.20 / 11.10 / 10.20 and minor 8.60 / 10.60 / 11.50 by inversion (root / first / second);
   diminished 14.20–15.50; augmented 12.10; minor seventh dyad 15.90; minor second dyad 20.40.
   *(Until 2026-10-24 the major triad read "8.20 / 10.20 / 11.10", ascending rather than in
   inversion order; tension heuristics, the complete triad table; ISS-166 audit, ledger row
   RP-17.)*
7. **Measured tension does not rank stylistic licence — it inverts it.** The suspension, the most
   regulated figure in the style, sits in the lower half of the table (16.65, against 21.40 for
   the passing note); the incidental collision of a passing note against held notes is the most
   tense (25.77). (Tension heuristics §2.9; 37-movement corpus 16.93 and 26.12, when this item
   called the suspension the least tense struck dissonance — in the current table the escape,
   appoggiatura and neighbour sit below it, and the suspension is not a struck figure.) A system that priced
   dissonance by tension alone would write cambiatas freely and suspensions sparingly. Use tension
   to choose *which sonority*; use the metric and figural grammar for *how a dissonance is
   treated*.
8. **`subset_spans.csv` alone cannot re-derive the voice-activity shares** — it lists only reduced
   spans of two bars or more under the activity window. The shares come from the full sampled
   timeline.
9. **Corpus caveats** (the merged 1,319-movement corpus, heuristics §1.2): **editorial ficta is
   marked nowhere** in the kern files, so every statement about ficta is inferred from sounding
   pitch; movements sound at various finals within a Mass (G and D in one Mass is common, and
   ordinary modal practice), so degree-relative statistics are transposition-proof but
   cross-Mass absolute-pitch unions should not be taken; the reduced-voice Benedictus movements
   (75 three-voice, one two-voice) are genuine practice, not file damage; and held anticipation
   into a cadential arrival is measured, not inferred — 20 events in 9,806 suspension cadences,
   0.2%. *(Until 2026-10-24 this item gave the 37-movement MIDI corpus's caveats as current:
   per-file performing transpositions; Nigra sum's Sanctus closing on G and Sicut lilium's
   Benedictus on B where their siblings close on D and F♯; cadence arrivals restruck rather than
   tied, so held anticipations nearly absent; Missa Nasce's second soprano on MIDI channel 11.
   Those described the retired transcriptions; heuristics §1.2 states the merged corpus's own;
   ISS-166 audit, ledger row RP-17.)*
10. **`ChantMelodyGeneratorTests.CorpusFitting_LiveEmittedPhraseSpans_StronglyBiasUnderTwelveSecondsAt64Bpm`
    fails on a clean tree.** It is ISS-131, pre-existing, generator-side, with no counterpoint code
    in its call graph. Do not chase it as a regression.

---

## 9. Verification practice this research has used

Worth keeping, because it is what makes the numbers trustworthy: **every headline statistic was
re-derived by independent code working from the raw CSV dumps, never from the analyzer's own
source.** The 37-movement surface heuristics went through two adversarial rounds; the tension
figures were re-derived from `tension_slices.csv` by separate code and checked against the live
`SonorityTensionOracle` value for value. Sampled event classifications were spot-checked row by
row. A number that has not survived that treatment should be labeled as such.

**What has NOT had that treatment, stated plainly (2026-08-16).** The 2026-08-15 corpus
enlargement, the three repairs after it (ISS-162, ISS-163, ISS-164), §15, and this document's
re-quote were verified in **one round, by their own author** — each headline re-derived from the
raw CSVs by separate code, which is the first half of the standard, but never handed to an
independent reader. That single round has been productive rather than reassuring: **nine
defects**, several in material that had already been checked once, catalogued in **ISS-166**.
Two of them had reached the constraint list §10, which is the part the engine reads. **Treat the
post-enlargement numbers as measured but not independently audited**, and expect an audit to
find more.

The technique that found nearly all of them is worth naming, because it is cheap and it is what
an auditor should do first: **take each new number, put the corresponding old number beside it,
and demand a reason for the difference.** Where the reason is "the corpus is twenty times
larger" the number is fine. Where there is no reason, there is a defect.

Engine changes are verified by the full suite plus `CounterpointSweep`, whose stored deployments
and hash baseline live under `%LOCALAPPDATA%\Zylafaun\AssetTesting\`. **Rewrite the hash baseline
after any change that legitimately moves composed output**, and say so in the commit.

---

## 10. What is not to be built unasked

- Automatic composing. Ruling D78 is explicit: it is not an objective and does not interest him.
  What binds is placement — any operation of consequence lives in the model or a service taking
  its arguments explicitly, and the view calls it.
- The Byrd and Lassus corners. The triangle needs them eventually, and the same measurement
  battery would serve, but the corpora are not acquired and he has not asked.
- Anything about diminished triads, until §7's measurement exists (D108.3).
- The mechanism for Phase 4's sonority layer (C25.6 reserves that choice for him).
- Any reintroduction of a span-level tension budget (C9-16 amendment).

---

## 11. Where this work runs — settled

**Settled 2026-08-06 by the user: the Palestrina style implementation runs in
`E:\ZylaphonX\Zylafaun-ctp` on `wip/counterpoint-agent-studio`.** His words, when asked whether it
should become its own thread: "no, it runs in the Counterpoint folder, definitely on the
Counterpoint branch." So it is not a ninth thread and takes no new row in the CLAUDE.md table — it
is work of the existing Counterpoint Agent Studio thread, in that thread's folder, under that
thread's branch.

That also fixes where the research documents belong. Until this ruling the style work was built in
the counterpoint tree while its research documents were committed on `wip/piano-roll`, which is why
the 2026-08-06 engine change needed a merge to reach the counterpoint tree. From here both the
documents and the code are committed on `wip/counterpoint-agent-studio` and travel to the other
trees by the periodic merge, not the reverse.

The standing rules apply as they do to every thread: one thread per folder, check the branch before
every commit, and read `ISSUES.md`, `LOOSE_ENDS.md` and `RULINGS.md` at session start.
